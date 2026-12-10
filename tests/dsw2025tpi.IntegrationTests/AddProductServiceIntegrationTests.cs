using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using FluentAssertions;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

using Dsw2025Tpi.Api;
using Dsw2025Tpi.Application.Dtos;
using Dsw2025Tpi.Data;
using Dsw2025Tpi.Domain.Entities;

namespace dsw2025tpi.IntegrationTests;

[Collection("IntegrationTests")]
public class AddProductServiceIntegrationTests
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory<Program> _factory;

    public AddProductServiceIntegrationTests(
        CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task AddProduct_WhenUnauthenticated_ReturnsUnauthorized()
    {
        // Arrange

        var request = new ProductModel.Request(
            $"SKU-{Guid.NewGuid():N}",
            $"INT-{Guid.NewGuid():N}",
            "Producto Test",
            "Descripción",
            100,
            10);

        // Act

        var response = await _client.PostAsJsonAsync(
            "/api/products",
            request);

        // Assert

        response.StatusCode
            .Should()
            .Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AddProduct_WhenAuthenticatedAsUser_ReturnsForbidden()
    {
        // Arrange

        var token = await AuthenticateAsync(
            $"user_{Guid.NewGuid():N}@mail.com",
            $"user_{Guid.NewGuid():N}".Substring(0, 8),
            "User");

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                token);

        var request = new ProductModel.Request(
            $"SKU-{Guid.NewGuid():N}",
            $"INT-{Guid.NewGuid():N}",
            "Producto Test",
            "Descripción",
            100,
            10);

        // Act

        var response = await _client.PostAsJsonAsync(
            "/api/products",
            request);

        // Assert

        response.StatusCode
            .Should()
            .Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AddProduct_WhenAuthenticatedAsAdmin_PersistsInSqliteAndReturnsCreated()
    {
        // Arrange

        var token = await AuthenticateAsync(
            $"admin_{Guid.NewGuid():N}@mail.com",
            $"admin_{Guid.NewGuid():N}".Substring(0, 8),
            "Admin");

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                token);

        var sku = $"SKU-{Guid.NewGuid():N}";

        var request = new ProductModel.Request(
            sku,
            $"INT-{Guid.NewGuid():N}",
            "Monitor Gamer",
            "Producto de prueba",
            1500,
            25);

        // Act

        var response = await _client.PostAsJsonAsync(
            "/api/products",
            request);

        // Assert HTTP

        response.StatusCode
            .Should()
            .Be(HttpStatusCode.Created);

        response.Headers.Location
            .Should()
            .NotBeNull();

        // Assert SQLite

        using var scope =
            _factory.Services.CreateScope();

        var dbContext =
            scope.ServiceProvider
                .GetRequiredService<Dsw2025TpiContext>();

        var product = await dbContext
            .Set<Product>()
            .FirstOrDefaultAsync(p => p.Sku == sku);

        product.Should().NotBeNull();

        product!.Sku.Should().Be(sku);
        product.Name.Should().Be("Monitor Gamer");
        product.StockQuantity.Should().Be(25);
        product.CurrentUnitPrice.Should().Be(1500);
    }

    [Fact]
    public async Task AddProduct_WhenSkuAlreadyExists_ReturnsBadRequest()
    {
        // Arrange

        var token = await AuthenticateAsync(
            $"admin_{Guid.NewGuid():N}@mail.com",
            $"admin_{Guid.NewGuid():N}".Substring(0, 8),
            "Admin");

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                token);

        var duplicatedSku =
            $"SKU-DUP-{Guid.NewGuid():N}";

        using (var scope =
               _factory.Services.CreateScope())
        {
            var dbContext =
                scope.ServiceProvider
                    .GetRequiredService<Dsw2025TpiContext>();

            var existingProduct =
                new Product(
                    duplicatedSku,
                    "Producto Existente",
                    100,
                    10,
                    "Categoría",
                    "INT-DUP");

            dbContext.Set<Product>()
                .Add(existingProduct);

            await dbContext.SaveChangesAsync();
        }

        var request = new ProductModel.Request(
            duplicatedSku,
            "INT-NUEVO",
            "Producto Duplicado",
            "Descripción",
            200,
            15);

        // Act

        var response = await _client.PostAsJsonAsync(
            "/api/products",
            request);

        // Assert

        response.StatusCode
            .Should()
            .Be(HttpStatusCode.BadRequest);
    }

    private async Task<string> AuthenticateAsync(
        string email,
        string username,
        string role)
    {
        using var scope =
            _factory.Services.CreateScope();

        var userManager =
            scope.ServiceProvider
                .GetRequiredService<UserManager<IdentityUser>>();

        var roleManager =
            scope.ServiceProvider
                .GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(
                new IdentityRole(role));
        }

        var user = new IdentityUser
        {
            UserName = username,
            Email = email,
            EmailConfirmed = true
        };

        await userManager.CreateAsync(
            user,
            "Password123!");

        await userManager.AddToRoleAsync(
            user,
            role);

        var loginRequest = new
        {
            Username = username,
            Password = "Password123!"
        };

        var loginResponse =
            await _client.PostAsJsonAsync(
                "/api/auth/login",
                loginRequest);

        loginResponse.EnsureSuccessStatusCode();

        var loginResult =
            await loginResponse.Content
                .ReadFromJsonAsync<LoginResponseDto>();

        return loginResult!.Token;
    }

    private sealed class LoginResponseDto
    {
        public string Token { get; set; } =
            string.Empty;
    }
}
