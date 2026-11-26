using Npgsql;
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var cs = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING") ?? "Host=localhost;Database=media_studio;Username=app;Password=app1234";
async Task<NpgsqlConnection> Db() { var c = new NpgsqlConnection(cs); await c.OpenAsync(); return c; }

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "equipment" }));
app.MapGet("/api/equipment", async () => {
    await using var db = await Db();
    await using var cmd = new NpgsqlCommand("SELECT id,name,category,description FROM equipment ORDER BY id", db);
    await using var r = await cmd.ExecuteReaderAsync();
    var list = new List<object>();
    while (await r.ReadAsync()) list.Add(new { id=r.GetInt32(0), name=r.GetString(1), category=r.GetString(2), description=r.GetString(3) });
    return Results.Ok(list);
});
app.MapGet("/api/equipment/{id:int}", async (int id) => {
    await using var db = await Db();
    await using var cmd = new NpgsqlCommand("SELECT id,name,category,description FROM equipment WHERE id=@id", db);
    cmd.Parameters.AddWithValue("id", id);
    await using var r = await cmd.ExecuteReaderAsync();
    if (!await r.ReadAsync()) return Results.NotFound(new { message="Equipment not found" });
    return Results.Ok(new { id=r.GetInt32(0), name=r.GetString(1), category=r.GetString(2), description=r.GetString(3) });
});
app.MapPost("/api/equipment", async (EquipmentRequest x) => {
    if (string.IsNullOrWhiteSpace(x.Name) || string.IsNullOrWhiteSpace(x.Category)) return Results.BadRequest(new { message="Name and category are required" });
    await using var db = await Db();
    await using var cmd = new NpgsqlCommand("INSERT INTO equipment(name,category,description) VALUES(@n,@c,@d) RETURNING id", db);
    cmd.Parameters.AddWithValue("n",x.Name); cmd.Parameters.AddWithValue("c",x.Category); cmd.Parameters.AddWithValue("d",x.Description ?? "");
    var id = (int)(await cmd.ExecuteScalarAsync())!;
    return Results.Created($"/api/equipment/{id}", new { id, x.Name, x.Category, x.Description });
});
await using (var db = await Db())
await using (var cmd = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS equipment(id SERIAL PRIMARY KEY,name TEXT NOT NULL,category TEXT NOT NULL,description TEXT NOT NULL DEFAULT ''); INSERT INTO equipment(name,category,description) SELECT v.name,v.category,v.description FROM (VALUES ('Камера Sony A6400','Камера','Камера для видеосъёмки'),('Микрофон Rode NT-USB','Микрофон','USB-микрофон'),('Штатив Manfrotto','Штатив','Универсальный штатив')) v(name,category,description) WHERE NOT EXISTS (SELECT 1 FROM equipment);", db))
    await cmd.ExecuteNonQueryAsync();
app.Run();
record EquipmentRequest(string Name, string Category, string? Description);
