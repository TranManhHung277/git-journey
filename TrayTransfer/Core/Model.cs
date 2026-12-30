using System.Text.Json;
namespace TrayTransfer.Core;
public enum Axis { X, Y, Z, R1, R2, R3 }
public enum MachineState { Idle, Running, Stopping, Fault }
public sealed class Recipe
{
    public string Name { get; set; } = "MODEL-01";
    public int ARows { get; set; } = 4;
    public int ACols { get; set; } = 6;
    public int BRows { get; set; } = 4;
    public int BCols { get; set; } = 6;
    public int Pickers { get; set; } = 3;
    public decimal PitchAX { get; set; } = 20;
    public decimal PitchAY { get; set; } = 20;
    public decimal PitchBX { get; set; } = 20;
    public decimal PitchBY { get; set; } = 20;
    // Point 0: safe pose; 1: A origin; 2: B origin; 3..5: spare.
    public Dictionary<Axis, decimal[]> Points { get; set; } = Enum.GetValues<Axis>().ToDictionary(a => a, _ => new decimal[6]);
    public Recipe Copy() => JsonSerializer.Deserialize<Recipe>(JsonSerializer.Serialize(this))!;
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 40) throw new ArgumentException("Tên model phải có 1–40 ký tự.");
        if (new[] { ARows, ACols, BRows, BCols }.Any(n => n < 1 || n > 30)) throw new ArgumentException("Hàng/cột phải trong 1–30.");
        if (Pickers is < 1 or > 3) throw new ArgumentException("Số picker phải trong 1–3.");
        if (new[] { PitchAX, PitchAY, PitchBX, PitchBY }.Any(n => n <= 0 || n > 1000)) throw new ArgumentException("Pitch phải trong (0,1000] mm.");
        foreach (var a in Enum.GetValues<Axis>())
            if (!Points.TryGetValue(a, out var p) || p is null || p.Length != 6 || p.Any(v => Math.Abs(v) > 10000)) throw new ArgumentException("Mỗi trục cần đúng 6 điểm, trong ±10000.");
    }
}
public sealed class ModelStore(string directory)
{
    readonly SemaphoreSlim gate = new(1,1);
    string FileName => Path.Combine(directory, "models.json");
    async Task<List<Recipe>> Read(CancellationToken ct)
    {
        if (!File.Exists(FileName)) return [];
        await using var f = File.OpenRead(FileName);
        var models = await JsonSerializer.DeserializeAsync<List<Recipe>>(f, cancellationToken: ct) ?? throw new InvalidDataException("Danh sách model không hợp lệ.");
        if (models.Count > 10 || models.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != models.Count) throw new InvalidDataException("Danh sách model trùng tên hoặc vượt 10.");
        models.ForEach(x => x.Validate()); return models;
    }
    public async Task<List<Recipe>> ListAsync(CancellationToken ct = default)
    { await gate.WaitAsync(ct); try { return await Read(ct); } finally { gate.Release(); } }
    public Task CopyAsync(string sourceName, string destinationName, CancellationToken ct = default)
    {
        return UpdateAsync(models => {
            var source = models.Find(x => StringComparer.OrdinalIgnoreCase.Equals(x.Name, sourceName));
            var destination = models.FindIndex(x => StringComparer.OrdinalIgnoreCase.Equals(x.Name, destinationName));
            if (source is null || destination < 0) throw new InvalidOperationException("Model không tồn tại.");
            if (source == models[destination]) throw new InvalidOperationException("Hãy chọn hai model khác nhau.");
            var copy = source.Copy();
            copy.Name = models[destination].Name;
            models[destination] = copy;
        }, ct);
    }
    public async Task SaveAsync(Recipe recipe, string? originalName = null, CancellationToken ct = default)
    {
        recipe.Validate(); var copy = recipe.Copy();
        await UpdateAsync(models => {
            var index = originalName is null ? -1 : models.FindIndex(x => string.Equals(x.Name, originalName, StringComparison.OrdinalIgnoreCase));
            if (models.Where((_,i) => i != index).Any(x => string.Equals(x.Name,copy.Name,StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Tên model đã tồn tại.");
            if (index >= 0) models[index] = copy;
            else { if (models.Count >= 10) throw new InvalidOperationException("Đã đủ 10 model."); models.Add(copy); }
        }, ct);
    }
    async Task UpdateAsync(Action<List<Recipe>> update, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        string? temp = null;
        try {
            var models = await Read(ct);
            update(models);
            Directory.CreateDirectory(directory); temp = Path.Combine(directory, Guid.NewGuid()+".tmp");
            await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(models,new JsonSerializerOptions { WriteIndented=true }),ct);
            File.Move(temp,FileName,true);
        } finally { if (temp is not null && File.Exists(temp)) File.Delete(temp); gate.Release(); }
    }
}
