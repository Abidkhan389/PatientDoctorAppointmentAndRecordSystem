using BuildingBlocks.Exceptions.Handler;
using Hangfire;
using Microsoft.OpenApi.Models;
using PatientDoctor.Application;
using PatientDoctor.Infrastructure;
using PatientDoctor.Infrastructure.Repositories.ReminderSchedulers;
using PatientDoctor.Infrastructure.Web.Extensions;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;

        //options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;


    });
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Your API", Version = "v1" });

    // Define the security scheme
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Bearer {token}\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    // Make sure Swagger UI requires a Bearer token for authorization
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] { }
        }
    });
});
builder.Services.AddExceptionHandler<CustomExceptionHandler>();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddApplicationServices();
builder.Services.AddCustomRateLimiting();
builder.Services.AddCarter();
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("CorsPolicy");
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapCarter();

app.UseStaticFiles();
app.MapControllers();
//app.UseMiddleware<GlobalExceptionMiddleware>(); // use here custom middleware
app.UseExceptionHandler(); //user here built-in exception handler
app.UseHangfireDashboard();
app.MapControllers()
   .RequireRateLimiting("global"); // default for all
// NOTE: the Hangfire server is already started by services.AddHangfireServer() (Infrastructure registration).
// Calling app.UseHangfireServer() as well would start a second, duplicate server.

// Reminder SMS needs real JazzSms credentials once Reminder:SmsEnabled is on: say so at startup.
var smsConfigProblem = ReminderSmsConfigCheck.FindProblem(app.Configuration);
if (smsConfigProblem is not null)
    app.Logger.LogWarning("{Problem}", smsConfigProblem);

// Daily recurring job: finds appointments 2 days away and queues one SMS reminder job for each.
// A scheduler problem (e.g. job database down) must not stop the API from starting.
try
{
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<ReminderScheduler>(
        "daily-appointment-reminders",
        scheduler => scheduler.ScheduleReminders(),
        "0 9 * * *", // every day at 09:00 Pakistan time
        new RecurringJobOptions { TimeZone = ReminderScheduler.PakistanTimeZone });
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Could not register the daily reminder job. Reminders will not run until this is fixed.");
}

app.Run();

