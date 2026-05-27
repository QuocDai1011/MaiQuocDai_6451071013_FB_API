using webhook_service.src.Services;

var builder = WebApplication.CreateBuilder(args);

// Add configuration from shared infrastructure folder
var sharedConfigPath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "infrastructure");
if (Directory.Exists(sharedConfigPath))
{
    builder.Configuration.AddJsonFile(
        Path.Combine(sharedConfigPath, "appsettings.json"),
        optional: true,
        reloadOnChange: true);
    builder.Configuration.AddJsonFile(
        Path.Combine(sharedConfigPath, $"appsettings.{builder.Environment.EnvironmentName}.json"),
        optional: true,
        reloadOnChange: true);
}

// ========================
// Services Registration
// ========================
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Webhook Service API",
        Version = "v1",
        Description = "Nhận và xử lý webhook events từ Facebook, publish vào Kafka topic raw_events"
    });
});

// DI registrations
builder.Services.AddSingleton<IKafkaProducerService, KafkaProducerService>();
builder.Services.AddSingleton<ISignatureVerifier, FacebookSignatureVerifier>();
builder.Services.AddScoped<IEventNormalizer, EventNormalizer>();

// ========================
// Build & Middleware
// ========================
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Webhook Service v1");
        c.RoutePrefix = "swagger";
    });
}

app.MapControllers();
app.Run();
