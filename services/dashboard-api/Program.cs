using dashboard_api.Services;
using dashboard_api.Workers;

var builder = WebApplication.CreateBuilder(args);

// ─── Controllers & Swagger ───────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Backend API - Facebook Page Manager", Version = "v1" });
});

// ─── HttpClient ──────────────────────────────────────────────────────────────
builder.Services.AddHttpClient("facebook", c =>
{
    c.Timeout = TimeSpan.FromSeconds(15);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("fb_api-backend/1.0");
});

// ─── Services ────────────────────────────────────────────────────────────────
// IFacebookApiClient: dịch vụ DUY NHẤT được gọi Facebook Graph API
builder.Services.AddScoped<IFacebookApiClient, FacebookApiClient>();

// IIdempotencyRepository: đảm bảo mỗi command chỉ thực thi 1 lần
builder.Services.AddScoped<IIdempotencyRepository, PostgresIdempotencyRepository>();

// ─── Hosted Services (Background Workers) ────────────────────────────────────
// CommandExecutorWorker: consume reply_commands + send_retry → gọi Facebook API
builder.Services.AddHostedService<CommandExecutorWorker>();

var app = builder.Build();

// ─── Middleware Pipeline ─────────────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Backend API v1");
        c.RoutePrefix = "swagger";
    });
}

app.MapControllers();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "backend-api", timestamp = DateTime.UtcNow }))
   .WithName("HealthCheck");

app.Run();
