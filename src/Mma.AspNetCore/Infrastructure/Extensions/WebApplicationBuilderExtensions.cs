namespace Mma.AspNetCore.Infrastructure.Extensions;

public static class WebApplicationBuilderExtensions
{
    public static WebApplicationBuilder ConfigureAppConfiguration(this WebApplicationBuilder builder)
    {
        builder.Configuration
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName.Trim(' ')}.json", optional: true, reloadOnChange: true)
            .AddSqlServerJson(source =>
            {
                source.ConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")!;
                source.TableName = "SysSettings";
                source.KeyColumn = "SysKey";
                source.JsonColumn = "SysValue";
                source.EnvironmentColumn = "Environment";
                source.Environment = builder.Environment.EnvironmentName;
                source.AutoCreateTable = true;
                source.Optional = true;
                source.MaxRetryAttempts = 5;
                source.RetryDelay = TimeSpan.FromSeconds(30);
                source.ReloadOnChange = true;
                source.ReloadInterval = TimeSpan.FromMinutes(5);
            })
            .AddEnvironmentVariables();

        return builder;
    }

    public static WebApplicationBuilder ConfigureSeriLog(this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, config) =>
        {
            config.Enrich.FromLogContext()
                .Enrich.WithMachineName()
                .WriteTo.Console()
                .WriteTo.MSSqlServer(
                    connectionString: context.Configuration.GetConnectionString("LogsConnection"),
                    sinkOptions: new MSSqlServerSinkOptions
                    {
                        TableName = "AppLogs",
                        AutoCreateSqlTable = true,
                        AutoCreateSqlDatabase = true
                    })
                .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
                .Enrich.WithProperty("ApplicationName", context.Configuration["Serilog:ApplicationName"])
                .Enrich.WithEnvironmentUserName()
                .ReadFrom.Configuration(context.Configuration);
        });

        return builder;
    }

    public static WebApplicationBuilder ConfigureStronglyTypedSettings(this WebApplicationBuilder builder)
    {
        IConfigurationSection appSettingsSection = builder.Configuration.GetSection("AppSettings");
        builder.Services.Configure<AppSettings>(appSettingsSection);
        return builder;
    }

    public static IMvcBuilder AddMmaApiControllers(this IServiceCollection services)
    {
        return services.AddControllers()
            .AddApplicationPart(typeof(BaseController).Assembly)
            .AddNewtonsoftJson(options =>
            {
                options.SerializerSettings.ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver();
                options.SerializerSettings.ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore;
            });
    }

    public static WebApplicationBuilder ConfigureAllowedServices(this WebApplicationBuilder builder)
    {
        builder.Services.AddMmaApiControllers();

        builder.Services.AddLogging();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSignalR();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.AddProblemDetails();

        builder.Services.AddSysSettingsHelper();
        builder.Services.AddTransient<Mma.AspNetCore.Services.Translator>();
        builder.Services.AddMmaEntityFrameworkInterceptors();

        return builder;
    }

    public static WebApplicationBuilder ConfigureApiVersioning(this WebApplicationBuilder builder)
    {
        builder.Services.AddApiVersioning(c =>
        {
            c.DefaultApiVersion = new ApiVersion(1, 0);
            c.AssumeDefaultVersionWhenUnspecified = true;
            c.ReportApiVersions = true;
            c.ApiVersionReader = ApiVersionReader.Combine(
                new UrlSegmentApiVersionReader(),
                new CookieApiVersionReader("version"));
        })
        .AddApiExplorer(options =>
        {
            options.GroupNameFormat = "'v'VVV";
            options.SubstituteApiVersionInUrl = true;
        });

        return builder;
    }

    public static WebApplicationBuilder ConfigureDataAccess(this WebApplicationBuilder builder)
    {
        builder.Services.AddDbContext<AuthenticationDbContext>((serviceProvider, options) =>
            options.UseSqlServer(builder.Configuration.GetConnectionString("AuthenticationConnection"))
                .AddInterceptors(
                    serviceProvider.GetRequiredService<SoftDeleteInterceptor>(),
                    serviceProvider.GetRequiredService<AuditUpdateInterceptor>(),
                    serviceProvider.GetRequiredService<AuditCreateInterceptor>()
                ));

        builder.Services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
            options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
                .AddInterceptors(
                    serviceProvider.GetRequiredService<SoftDeleteInterceptor>(),
                    serviceProvider.GetRequiredService<AuditUpdateInterceptor>(),
                    serviceProvider.GetRequiredService<AuditCreateInterceptor>()
                ));

        return builder;
    }

    public static WebApplicationBuilder ConfigureJwtAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<JwtConfig>(builder.Configuration.GetSection("JWT"));
        var jwtConfig = builder.Configuration.GetSection("JWT").Get<JwtConfig>();

        TokenValidationParameters tokenValidationParameters = new()
        {
            TokenDecryptionKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtConfig!.TokenDecryptionKey)),
            ValidateAudience = true,
            ValidAudience = jwtConfig.ValidAudience,
            ValidateIssuer = true,
            ValidIssuer = jwtConfig.ValidIssuer,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtConfig.IssuerSigningKey)),
            RequireSignedTokens = true,
            ValidateTokenReplay = false
        };

        builder.Services.AddSingleton(tokenValidationParameters);

        builder.Services.AddIdentity<AppUser, AppRole>(options => options.SignIn.RequireConfirmedAccount = true)
            .AddEntityFrameworkStores<AuthenticationDbContext>()
            .AddDefaultTokenProviders();

        builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.SaveToken = true;
            options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
            options.TokenValidationParameters = tokenValidationParameters;
        });

        builder.Services.AddAuthorization();

        return builder;
    }

    public static WebApplicationBuilder ConfigureRedisCache(this WebApplicationBuilder builder)
    {
        builder.Services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = $"{builder.Configuration.GetValue<string>("Redis:Server")}:{builder.Configuration.GetValue<int>("Redis:Port")}";
            options.ConfigurationOptions = Redis.ConfigurationOptions.Parse(options.Configuration);
            options.ConfigurationOptions.Password = builder.Configuration.GetValue<string>("Redis:Password");
        });

        return builder;
    }

    public static WebApplicationBuilder ConfigureSwagger(this WebApplicationBuilder builder, string apiTitle = "Mma.AppApi")
    {
        builder.Services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo { Title = apiTitle, Version = "v1" });
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.ApiKey,
                Scheme = "Bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "JWT Authorization header using the Bearer scheme."
            });
        });

        return builder;
    }

    public static WebApplicationBuilder ConfigurePollyResilience(this WebApplicationBuilder builder)
    {
        builder.Services.AddResiliencePipeline("proxy-services", pipelineBuilder =>
        {
            pipelineBuilder
                .AddRetry(new RetryStrategyOptions
                {
                    MaxRetryAttempts = builder.Configuration.GetValue<int>("Polly:MaxRetryAttempts"),
                    Delay = TimeSpan.FromSeconds(builder.Configuration.GetValue<int>("Polly:Delay"))
                })
                .AddTimeout(TimeSpan.FromSeconds(builder.Configuration.GetValue<int>("Polly:Timeout")));
        });

        return builder;
    }

    public static WebApplicationBuilder ConfigureFluentEmail(this WebApplicationBuilder builder)
    {
        builder.Services
            .AddFluentEmail(builder.Configuration.GetValue<string>("SMTP:Email"))
            .AddRazorRenderer()
            .AddSmtpSender(new SmtpClient
            {
                Host = builder.Configuration.GetValue<string>("SMTP:SmtpServer")!,
                Port = builder.Configuration.GetValue<int>("SMTP:Port"),
                Credentials = new NetworkCredential(
                    builder.Configuration.GetValue<string>("SMTP:Email"),
                    builder.Configuration.GetValue<string>("SMTP:Password")),
                EnableSsl = builder.Configuration.GetValue<bool>("SMTP:EnableSsl")
            });

        return builder;
    }

    public static WebApplicationBuilder ConfigureHangfire(this WebApplicationBuilder builder)
    {
        builder.Services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_170)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(builder.Configuration.GetConnectionString("HangfireConnection"),
                new SqlServerStorageOptions
                {
                    CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                    SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                    QueuePollInterval = TimeSpan.Zero,
                    UseRecommendedIsolationLevel = true,
                    DisableGlobalLocks = true
                })
            .WithJobExpirationTimeout(TimeSpan.FromHours(1)));

        return builder;
    }

    public static WebApplicationBuilder ConfigureHealthChecks(this WebApplicationBuilder builder)
    {
        builder.Services.AddHealthChecks()
            .AddSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")!);

        return builder;
    }

    public static WebApplicationBuilder ConfigureRateLimiting(this WebApplicationBuilder builder)
    {
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("auth", httpContext =>
                System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
        });

        return builder;
    }
}
