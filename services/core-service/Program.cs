using core_service.src.Services;
using core_service.src.Workers;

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

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddHttpClient("groq", c =>
{
    c.Timeout = TimeSpan.FromSeconds(30);
});

// Services
builder.Services.AddSingleton<ISpamDetector, SpamDetector>();
builder.Services.AddScoped<IAiAnalyzer, GroqAnalyzer>();
builder.Services.AddSingleton<IKafkaReplyCommandPublisher, KafkaReplyCommandPublisher>();

// Hosted Services
builder.Services.AddHostedService<EventProcessorWorker>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.Run();
