
using CorePay.Application.Interfaces.Services;
using CorePay.Infrastructure.Services;
using CorePay.Persistance.Implementations.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;
using System.Text;

namespace CorePay.Infrastructure
{
    public static class InfrastructureRegistration
    {
        private const int MINUTE = 5;
        public static IServiceCollection RegistrateInfrastructure(this IServiceCollection services
                                                    , IConfiguration configuration)
        {
            services.AddAuthentication(opt =>
            {
                opt.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                opt.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
           .AddJwtBearer(opt =>
           {
               opt.TokenValidationParameters = new TokenValidationParameters()
               {
                   ValidateAudience = true,
                   ValidateIssuer = true,
                   ValidateIssuerSigningKey = true,
                   ValidateLifetime = true,

                   ValidAudience = configuration["JWT:Audience"],
                   ValidIssuer = configuration["JWT:Issuer"],
                   IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(configuration["JWT:SecretKey"])),
                   LifetimeValidator = (_, exp, token, _) => exp is not null && token is not null ? exp > DateTime.UtcNow : false,

                   ClockSkew = TimeSpan.Zero


               };
           });


            services.AddSingleton<IConnectionMultiplexer>(ConnectionMultiplexer.Connect("localhost:6379"));

            services.AddScoped<IEmailService, EmailService>();
            services.AddScoped<ITokenService, TokenService>();
            services.AddScoped<ISystemValueGeneratorService, SystemValueGeneratorService>();
            services.AddScoped<ICurrentUserService, CurrentUserService>();
            services.AddScoped<IRedisCasheService, RedisCasheService>();
            services.AddScoped<IOtpService, OtpService>();
            services.AddScoped<ITransferService, TransferService>();
            services.AddScoped<IOutboxService, OutboxService>();
            services.AddScoped<IEmailExceptionClassifier, EmailExceptionClassifier>();

            return services;
        }
    }
}
