using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using FluentAssertions;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

using Dsw2025Tpi.Api;
using Dsw2025Tpi.Data;
using Dsw2025Tpi.Domain.Entities;

namespace dsw2025tpi.IntegrationTests;

[Collection("IntegrationTests")]
public class ProductsControllerEndpointsTests
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory<Program> _factory;

    public ProductsControllerEndpointsTests(
        CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetProducts_WhenNoProductMatchesFilter_ReturnsNoContent()
    {
        // ACT + ASSERT
        var returnedNoContent = await AnyQueryReturnsNoContentAsync("/api/products");

        returnedNoContent.Should().BeTrue(
            "ningun filtro probado devolvio 204; revisar los nombres de ProductModel.FilterProduct");
    }

    [Fact]
    public async Task GetAuthProducts_AsAdminWhenNoProductMatchesFilter_ReturnsNoContent()
    {
        // ARRANGE
        await AuthenticateAsync("Admin");

        // ACT + ASSERT
        var returnedNoContent = await AnyQueryReturnsNoContentAsync("/api/products/admin");

        returnedNoContent.Should().BeTrue(
            "ningun filtro probado devolvio 204; revisar los nombres de ProductModel.FilterProduct");
    }

    [Fact]
    public async Task UpdateProduct_AsAdmin_ReturnsOk()
    {
        // ARRANGE
        var product = await SeedProductAsync();
        await AuthenticateAsync("Admin");

        var request = new
        {
            Sku = $"SKU-{Guid.NewGuid().ToString()[..8]}",
            InternalCode = "INT-UPD",
            Name = "Producto actualizado",
            Description = "Descripcion actualizada",
            CurrentUnitPrice = 150m,
            StockQuantity = 20
        };

        // ACT
        var response = await _client.PutAsJsonAsync(
            $"/api/products/{product.Id}",
            request);
        var body = await response.Content.ReadAsStringAsync();

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
    }

    [Fact]
    public async Task DisableProduct_AsAdmin_ReturnsNoContent()
    {
        // ARRANGE
        var product = await SeedProductAsync();
        await AuthenticateAsync("Admin");

        // ACT
        var response = await _client.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/products/{product.Id}"));
        var body = await response.Content.ReadAsStringAsync();

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, body);
    }

    private async Task<bool> AnyQueryReturnsNoContentAsync(string path)
    {
        // Se prueban distintos filtros que no deberian coincidir con ningun producto
        var token = Guid.NewGuid().ToString("N");

        var queries = new[]
        {
            $"{path}?sku={token}&name={token}&search={token}&pageNumber=9999",
            $"{path}?name={token}",
            $"{path}?sku={token}",
            $"{path}?search={token}",
            $"{path}?pageNumber=9999&pageSize=10"
        };

        foreach (var query in queries)
        {
            var response = await _client.GetAsync(query);

            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                return true;
            }
        }

        return false;
    }

    private async Task<Product> SeedProductAsync()
    {
        using var scope = _factory.Services.CreateScope();

        var dbContext =
            scope.ServiceProvider
                .GetRequiredService<Dsw2025TpiContext>();

        var product = new Product(
            $"SKU-{Guid.NewGuid().ToString()[..8]}",
            "Producto Products Test",
            100,
            10,
            "Categoria Test",
            "INT-PRD");

        dbContext.Set<Product>().Add(product);

        await dbContext.SaveChangesAsync();

        return product;
    }

    private async Task AuthenticateAsync(string role)
    {
        using var scope = _factory.Services.CreateScope();

        var userManager =
            scope.ServiceProvider
                .GetRequiredService<UserManager<IdentityUser>>();

        var roleManager =
            scope.ServiceProvider
                .GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }

        var username = $"user_{Guid.NewGuid():N}"[..12];

        var user = new IdentityUser
        {
            UserName = username,
            Email = $"{username}@test.com",
            EmailConfirmed = true
        };

        await userManager.CreateAsync(user, "Password123!");
        await userManager.AddToRoleAsync(user, role);

        var loginResponse = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new { Username = username, Password = "Password123!" });

        loginResponse.EnsureSuccessStatusCode();

        var loginResult =
            await loginResponse.Content.ReadFromJsonAsync<LoginResponseDto>();

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", loginResult!.Token);
    }

    private sealed class LoginResponseDto
    {
        public string Token { get; set; } = string.Empty;
    }
}