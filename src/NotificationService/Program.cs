using Npgsql;
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var cs = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING") ?? "Host=localhost;Database=media_studio;Username=app;Password=app1234";
async Task<NpgsqlConnection> Db() { var c=new NpgsqlConnection(cs); await c.OpenAsync(); return c; }
app.MapGet("/health",()=>Results.Ok(new { status="healthy",service="notification" }));
app.MapPost("/api/notifications",async (NotificationRequest x)=>{
    if(string.IsNullOrWhiteSpace(x.Message)) return Results.BadRequest(new { message="message is required" });
    await using var db=await Db();
    await using var cmd=new NpgsqlCommand("INSERT INTO notification_logs(message,booking_id) VALUES(@m,@b) RETURNING id,created_at",db);
    cmd.Parameters.AddWithValue("m",x.Message); cmd.Parameters.AddWithValue("b",(object?)x.BookingId ?? DBNull.Value);
    await using var r=await cmd.ExecuteReaderAsync(); await r.ReadAsync();
    var result=new { id=r.GetInt32(0),message=x.Message,bookingId=x.BookingId,createdAt=r.GetDateTime(1) };
    app.Logger.LogInformation("Notification recorded: {Message}",x.Message);
    return Results.Created($"/api/notifications/{result.id}",result);
});
app.MapGet("/api/notifications",async ()=>{
    await using var db=await Db();
    await using var cmd=new NpgsqlCommand("SELECT id,message,booking_id,created_at FROM notification_logs ORDER BY id DESC",db);
    await using var r=await cmd.ExecuteReaderAsync(); var rows=new List<object>();
    while(await r.ReadAsync()) rows.Add(new { id=r.GetInt32(0),message=r.GetString(1),bookingId=r.IsDBNull(2)?(Guid?)null:r.GetGuid(2),createdAt=r.GetDateTime(3) });
    return Results.Ok(rows);
});
await using(var db=await Db())
await using(var cmd=new NpgsqlCommand("CREATE TABLE IF NOT EXISTS notification_logs(id SERIAL PRIMARY KEY,message TEXT NOT NULL,booking_id UUID NULL,created_at TIMESTAMPTZ NOT NULL DEFAULT NOW());",db))
    await cmd.ExecuteNonQueryAsync();
app.Run();
record NotificationRequest(string Message,Guid? BookingId);
