using Microsoft.Data.SqlClient;
using System.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();
app.UseCors();
app.UseStaticFiles();

const string connStr =
    "Server=192.168.52.113;Database=DB26JS2A_F2;User Id=sa;Password=Js2+;TrustServerCertificate=True;";

app.MapGet("/", () => "DamageLogs API is running!");

app.MapPost("/api/damage-logs", async (DamageLogCreateDto req, IWebHostEnvironment env) =>
{
    if (string.IsNullOrWhiteSpace(req.LocationName) ||
        string.IsNullOrWhiteSpace(req.DamageLevel) ||
        string.IsNullOrWhiteSpace(req.DisasterType))
    {
        return Results.BadRequest(new { message = "必須項目が不足しています。" });
    }

    string? photoPath = null;

    if (!string.IsNullOrWhiteSpace(req.ImageBase64))
    {
        var base64Part = req.ImageBase64.Contains(",")
            ? req.ImageBase64.Split(',')[1]
            : req.ImageBase64;

        var ext = req.ImageBase64.Contains("image/png") ? ".png" : ".jpg";
        var fileName = $"{Guid.NewGuid():N}{ext}";
        var uploadDir = Path.Combine(env.WebRootPath ?? "wwwroot", "uploads");
        Directory.CreateDirectory(uploadDir);

        var fullPath = Path.Combine(uploadDir, fileName);
        await File.WriteAllBytesAsync(fullPath, Convert.FromBase64String(base64Part));
        photoPath = $"/uploads/{fileName}";
    }

    const string sql = @"
        INSERT INTO dbo.DamageLogs
            (UserID, LocationName, DamageLevel, DisasterType, FieldMemo, PhotoPath, Latitude, Longitude, Status, SubmittedAt)
        VALUES
            (@UserId, @LocationName, @DamageLevel, @DisasterType, @FieldMemo, @PhotoPath, @Latitude, @Longitude, N'承認待ち', SYSDATETIME());
        SELECT CAST(SCOPE_IDENTITY() AS int);";

    using var conn = new SqlConnection(connStr);
    using var cmd = new SqlCommand(sql, conn);

    cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = req.UserId > 0 ? req.UserId : 1;
    cmd.Parameters.Add("@LocationName", SqlDbType.NVarChar, 255).Value = req.LocationName.Trim();
    cmd.Parameters.Add("@DamageLevel", SqlDbType.NVarChar, 20).Value = req.DamageLevel.Trim();
    cmd.Parameters.Add("@DisasterType", SqlDbType.NVarChar, 50).Value = req.DisasterType.Trim();
    cmd.Parameters.Add("@FieldMemo", SqlDbType.NVarChar, -1).Value =
        string.IsNullOrWhiteSpace(req.FieldMemo) ? DBNull.Value : req.FieldMemo.Trim();
    cmd.Parameters.Add("@PhotoPath", SqlDbType.NVarChar, 500).Value =
        (object?)photoPath ?? DBNull.Value;
    cmd.Parameters.Add("@Latitude", SqlDbType.Decimal).Value = req.Latitude;
    cmd.Parameters.Add("@Longitude", SqlDbType.Decimal).Value = req.Longitude;
    cmd.Parameters["@Latitude"].Precision = 9;
    cmd.Parameters["@Latitude"].Scale = 6;
    cmd.Parameters["@Longitude"].Precision = 9;
    cmd.Parameters["@Longitude"].Scale = 6;

    await conn.OpenAsync();
    var newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());

    return Results.Ok(new { logId = newId, photoPath, status = "承認待ち" });
});

app.MapGet("/api/damage-logs/approved", async (HttpRequest httpReq) =>
{
    const string sql = @"
        SELECT LogID, LocationName, DamageLevel, DisasterType, FieldMemo, PhotoPath, Latitude, Longitude, SubmittedAt
        FROM dbo.DamageLogs
        WHERE Status = N'運営承認済み'
        ORDER BY LogID DESC;";

    var list = new List<object>();
    var baseUrl = $"{httpReq.Scheme}://{httpReq.Host}";

    using var conn = new SqlConnection(connStr);
    using var cmd = new SqlCommand(sql, conn);
    await conn.OpenAsync();

    using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
        var rawPhoto = reader["PhotoPath"] as string;
        var resolvedPhoto = string.IsNullOrWhiteSpace(rawPhoto)
            ? null
            : (rawPhoto.StartsWith("http") ? rawPhoto : $"{baseUrl}{rawPhoto}");

        list.Add(new
        {
            logId = reader.GetInt32(0),
            locationName = reader.GetString(1),
            damageLevel = reader.GetString(2),
            disasterType = reader.GetString(3),
            fieldMemo = reader["FieldMemo"] as string ?? "",
            photoUrl = resolvedPhoto,
            latitude = reader["Latitude"] == DBNull.Value ? (decimal?)null : reader.GetDecimal(6),
            longitude = reader["Longitude"] == DBNull.Value ? (decimal?)null : reader.GetDecimal(7),
            submittedAt = reader["SubmittedAt"] == DBNull.Value ? null : reader.GetDateTime(8).ToString("yyyy/MM/dd HH:mm")
        });
    }

    return Results.Ok(list);
});

app.Run();

record DamageLogCreateDto(
    int UserId,
    string LocationName,
    string DamageLevel,
    string DisasterType,
    string? FieldMemo,
    string? ImageBase64,
    decimal Latitude,
    decimal Longitude
);