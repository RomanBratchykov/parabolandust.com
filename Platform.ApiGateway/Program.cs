using Microsoft.OpenApi.Models;
using Platform.ApiGateway;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Authentication;
using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddPlatformAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddTransforms(context => context.AddRequestHeaderRemove("X-User-Id"))
    .AddServiceDiscoveryDestinationResolver();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Platform Gateway",
        Version = "v1",
        Description = "Forwards Accounts, Newsletters, GameStats, Payments and Aggregator APIs. " +
            "Request and response schemas are documented by each backend service."
    });
    var provider = builder.Configuration["Authentication:Provider"];
    var authority = builder.Configuration["Authentication:Authority"]?.TrimEnd('/');
    if (provider is "IdentityServer" or "Keycloak" && Uri.TryCreate(authority, UriKind.Absolute, out _))
    {
        var authorizeUrl = provider == "Keycloak"
            ? new Uri($"{authority}/protocol/openid-connect/auth")
            : new Uri($"{authority}/connect/authorize");
        var tokenUrl = provider == "Keycloak"
            ? new Uri($"{authority}/protocol/openid-connect/token")
            : new Uri($"{authority}/connect/token");
        options.AddSecurityDefinition("oauth2", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.OAuth2,
            Flows = new OpenApiOAuthFlows
            {
                AuthorizationCode = new OpenApiOAuthFlow
                {
                    AuthorizationUrl = authorizeUrl,
                    TokenUrl = tokenUrl,
                    Scopes = new Dictionary<string, string>
                    {
                        ["openid"] = "OpenID",
                        ["profile"] = "Profile",
                        ["orders.read"] = "Read orders/accounts",
                        ["orders.write"] = "Write orders/accounts",
                        ["products.read"] = "Read products/newsletters",
                        ["products.write"] = "Write products/newsletters"
                    }
                }
            }
        });
    }
    else
    {
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste an access token issued by Auth Service."
        });
    }
});

var app = builder.Build();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<GatewayTrafficMiddleware>();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.OAuthClientId("swagger");
        options.OAuthUsePkce();
    });
}

app.MapReverseProxy();
app.MapDefaultEndpoints();
app.Run();
