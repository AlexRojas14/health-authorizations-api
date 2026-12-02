using HealthAuthorizations.EventsConsumer;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<ConsumerOptions>()
    .Bind(builder.Configuration.GetSection(ConsumerOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.Password), "RabbitMq:Password is required (user-secrets or environment).")
    .ValidateOnStart();
builder.Services.AddSingleton<ProcessedMessages>();
builder.Services.AddHostedService<AuthorizationEventsConsumer>();

await builder.Build().RunAsync();
