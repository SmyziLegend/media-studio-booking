using Npgsql;
using System.Net.Http.Json;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient();
var app = builder.Build();
var cs = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING") ?? "Host=localhost;Database=media_studio;Username=app;Password=app1234";
var equipmentUrl = Environment.GetEnvironmentVariable("EQUIPMENT_SERVICE_URL") ?? "http://localhost:8081";
var notificationUrl = Environment.GetEnvironmentVariable("NOTIFICATION_SERVICE_URL") ?? "http://localhost:8082";
async Task<NpgsqlConnection> Db() { var c = new NpgsqlConnection(cs); await c.OpenAsync(); return c; }

app.MapGet("/health", () => Results.Ok(new { status="healthy", service="booking" }));
app.MapGet("/api/bookings", async () => {
    await using var db = await Db();
    await using var cmd = new NpgsqlCommand("SELECT id,equipment_id,borrower_name,start_at,end_at,status FROM bookings ORDER BY start_at",db);
    await using var r = await cmd.ExecuteReaderAsync();
    var rows = new List<object>();
    while(await r.ReadAsync()) rows.Add(new { id=r.GetGuid(0), equipmentId=r.GetInt32(1), borrowerName=r.GetString(2), startAt=r.GetDateTime(3), endAt=r.GetDateTime(4), status=r.GetString(5) });
    return Results.Ok(rows);
});
app.MapPost("/api/bookings", async (BookingRequest x, IHttpClientFactory factory) => {
    if (x.EquipmentId <= 0 || string.IsNullOrWhiteSpace(x.BorrowerName)) return Results.BadRequest(new { message="equipmentId and borrowerName are required" });
    if (x.StartAt >= x.EndAt || x.StartAt <= DateTimeOffset.UtcNow) return Results.BadRequest(new { message="Choose a future interval; startAt must be before endAt" });
    var http = factory.CreateClient();
    HttpResponseMessage check;
    try { check = await http.GetAsync($"{equipmentUrl}/api/equipment/{x.EquipmentId}"); }
    catch { return Results.Problem("Equipment Service unavailable",statusCode:503); }
    if (check.StatusCode == System.Net.HttpStatusCode.NotFound) return Results.BadRequest(new { message="Equipment does not exist" });
    if (!check.IsSuccessStatusCode) return Results.Problem("Could not check equipment",statusCode:503);

    await using var db = await Db();
    await using (var q = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM bookings WHERE equipment_id=@id AND status='Active' AND start_at < @end AND end_at > @start)",db)) {
        q.Parameters.AddWithValue("id",x.EquipmentId); q.Parameters.AddWithValue("start",x.StartAt); q.Parameters.AddWithValue("end",x.EndAt);
        if ((bool)(await q.ExecuteScalarAsync())!) return Results.Conflict(new { message="Equipment is already booked for this period" });
    }
    var id = Guid.NewGuid();
    await using (var insert = new NpgsqlCommand("INSERT INTO bookings(id,equipment_id,borrower_name,start_at,end_at,status) VALUES(@id,@equipment,@name,@start,@end,'Active')",db)) {
        insert.Parameters.AddWithValue("id",id); insert.Parameters.AddWithValue("equipment",x.EquipmentId); insert.Parameters.AddWithValue("name",x.BorrowerName); insert.Parameters.AddWithValue("start",x.StartAt); insert.Parameters.AddWithValue("end",x.EndAt);
        await insert.ExecuteNonQueryAsync();
    }
    try { await http.PostAsJsonAsync($"{notificationUrl}/api/notifications",new { message=$"Создано бронирование {id} для {x.BorrowerName}", bookingId=id }); }
    catch(Exception ex) { app.Logger.LogWarning(ex,"Notification service unavailable"); }
    return Results.Created($"/api/bookings/{id}",new { id,x.EquipmentId,x.BorrowerName,x.StartAt,x.EndAt,status="Active" });
});
app.MapDelete("/api/bookings/{id:guid}", async (Guid id) => {
    await using var db = await Db();
    await using var cmd = new NpgsqlCommand("UPDATE bookings SET status='Cancelled' WHERE id=@id AND status='Active'",db);
    cmd.Parameters.AddWithValue("id",id);
    return await cmd.ExecuteNonQueryAsync()==0 ? Results.NotFound(new { message="Active booking not found" }) : Results.Ok(new { message="Booking cancelled",id });
});
await using (var db = await Db())
await using (var cmd = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS bookings(id UUID PRIMARY KEY,equipment_id INTEGER NOT NULL,borrower_name TEXT NOT NULL,start_at TIMESTAMPTZ NOT NULL,end_at TIMESTAMPTZ NOT NULL,status TEXT NOT NULL); CREATE INDEX IF NOT EXISTS ix_bookings_dates ON bookings(equipment_id,start_at,end_at);",db))
    await cmd.ExecuteNonQueryAsync();
app.Run();
record BookingRequest(int EquipmentId,string BorrowerName,DateTimeOffset StartAt,DateTimeOffset EndAt);
