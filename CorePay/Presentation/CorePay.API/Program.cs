
using CorePay.API.BackgroundServices;
using CorePay.API.Middlewares;
using CorePay.Application;
using CorePay.Domain.Entities;
using CorePay.Infrastructure;
using CorePay.Persistance;
using CorePay.Persistance.Data_Access_Layer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Serilog;
using System.Text.Json.Serialization;


namespace CorePay.API
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .Enrich.FromLogContext()
                .WriteTo.Seq("http://localhost:5341")
                .CreateLogger();



            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.

            builder.Host.UseSerilog();

            builder.Services.AddControllers()
                .AddJsonOptions(opt =>
                {
                    opt.JsonSerializerOptions.Converters
                        .Add(new JsonStringEnumConverter());
                });

            // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(opt =>
            {
                opt.SwaggerDoc("v1", new OpenApiInfo { Title = "CorePay API", Version = "v3" });
                opt.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    In = ParameterLocation.Header,
                    Description = "Please enter token",
                    Name = "Authorization",
                    Type = SecuritySchemeType.Http,
                    BearerFormat = "JWT",
                    Scheme = "bearer"
                });

                opt.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type=ReferenceType.SecurityScheme,
                    Id="Bearer"
                }
            },
            new string[]{}
        }
    });
            });

            builder.Services.RegistrateApplication();

            builder.Services.RegistratePersistance();



            builder.Services.AddDbContextFactory<AppDbContext>(opt => opt.UseSqlServer
                        (builder.Configuration.GetConnectionString("default")
                        ,sql=>sql.EnableRetryOnFailure(maxRetryCount:3,
                                                       maxRetryDelay: TimeSpan.FromSeconds(2),
                                                       errorNumbersToAdd: new[] {1205})));



            builder.Services.AddIdentity<AppUser, IdentityRole<Guid>>(opt =>
            {
                opt.User.RequireUniqueEmail = true;

                opt.SignIn.RequireConfirmedEmail = false;

                opt.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(3);
                opt.Lockout.MaxFailedAccessAttempts = 4;

                opt.Password.RequiredUniqueChars = 3;
                opt.Password.RequireNonAlphanumeric = false;
                opt.Password.RequiredLength = 7;
            })
                                    .AddDefaultTokenProviders()
                                    .AddEntityFrameworkStores<AppDbContext>();

            builder.Services.RegistrateInfrastructure(builder.Configuration);

            builder.Services.AddHostedService<CardExpirationWorker>();
            builder.Services.AddHostedService<OutboxWorker>();



            var app = builder.Build();

            app.UseSerilogRequestLogging();

            app.UseMiddleware<GlobalExceptionMiddleware>();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            using (var scope = app.Services.CreateScope())
            {
                await app.UseDbContextInitalizer();
            }

            app.UseHttpsRedirection();

            app.UseAuthentication();
            app.UseAuthorization();


            app.MapControllers();

            app.Run();
        }
    }
}
