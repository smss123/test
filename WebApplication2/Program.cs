using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 1. REGISTER SERVICES
// ==========================================

builder.Services.AddControllers();
builder.Services.AddMemoryCache();
// builder.Services.AddRazorPages(options =>
// {
//     options.Conventions.AddFolderRouteModelConvention("/", model =>
//     {
//         foreach (var selector in model.Selectors)
//         {
//             if (selector.AttributeRouteModel != null)
//             {
//                 // Prepends "page/" to the default folder structure template
//                 selector.AttributeRouteModel.Template = "page/" + selector.AttributeRouteModel.Template;
//             }
//         }
//     });
// });
builder.Services.AddRazorPages()
    .WithRazorPagesRoot("/page"); 
// Pure Native .NET 9 OpenAPI Configuration (Fully handles Microsoft.OpenApi v2.x types)
// Pure Native .NET 9 OpenAPI Configuration (Supports Microsoft.OpenApi v2.x)
//builder.Services.AddHttpClient<MyApiService>(); for Register service client
builder.Services.AddHttpClient();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        if (document.Components == null)
        {
            document.Components = new OpenApiComponents();
        }
        
        if (document.Components.SecuritySchemes == null)
        {
            document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>();
        }
        
        var securitySchemeId = "Bearer";

        var securityScheme = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            In = ParameterLocation.Header,
            BearerFormat = "JWT",
            Description = "Enter your raw JWT token string directly below:"
        };

        document.Components.SecuritySchemes[securitySchemeId] = securityScheme;

        // Fix: Use the official v2.x constructor signature (Requires 2 arguments: schemeId and the parent document)
        var schemeReference = new OpenApiSecuritySchemeReference(securitySchemeId, document);

        var securityRequirement = new OpenApiSecurityRequirement
        {
            { schemeReference, new List<string>() }
        };

        // Fix: Loop through operations manually to ensure the padlock attaches directly to endpoints
        if (document.Paths != null)
        {
            foreach (var pathItem in document.Paths.Values)
            {
                if (pathItem.Operations == null) continue;

                foreach (var operation in pathItem.Operations.Values)
                {
                    operation.Security ??= new List<OpenApiSecurityRequirement>();
                    operation.Security.Add(securityRequirement);
                }
            }
        }

        return Task.CompletedTask;
    });
});


// Configure JWT Authentication
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
    };
});

builder.Services.AddAuthorization();

var app = builder.Build();

// ==========================================
// 2. MIDDLEWARE REQUEST PIPELINE
// ==========================================

if (app.Environment.IsDevelopment())
{
    // Emits the native specification payload document at: /openapi/v1.json
    app.MapOpenApi();

    // Binds Swagger UI webpage directly onto that native document source path
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "My Native API v1");
    });
}

// NOTE: app.UseHttpsRedirection() is excluded to fix your local Java connectivity issue
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
