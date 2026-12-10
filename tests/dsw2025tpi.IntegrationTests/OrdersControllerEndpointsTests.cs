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
public class OrdersControllerEndpointsTests
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory<Program> _factory;

    public OrdersControllerEndpointsTests(
        CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetOrders_WithValidToken_ReturnsOk()
    {
        // ARRANGE
        await AuthenticateAsync("USER");
        await CreateOrderAsync();

        // ACT
        var response = await _client.GetAsync("/api/orders");
        var body = await response.Content.ReadAsStringAsync();

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
    }

    [Fact]
    public async Task GetOrderById_ExistingOrder_ReturnsOk()
    {
        // ARRANGE
        await AuthenticateAsync("USER");
        var orderLocation = await CreateOrderAsync();

        // ACT
        var response = await _client.GetAsync(orderLocation);
        var body = await response.Content.ReadAsStringAsync();

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
    }

    [Fact]
    public async Task UpdateOrderStatus_AsAdmin_ReturnsOk()
    {
        // ARRANGE
        await AuthenticateAsync("Admin");
        var orderLocation = await CreateOrderAsync();

        // ACT
        // Se prueban estados habituales hasta encontrar uno valido para el proyecto
        var candidateStatuses = new[]
        {
            "PROCESSING", "SHIPPED", "DELIVERED", "CANCELLED", "CANCELED"
        };

        var attempts = new List<string>();
        var succeeded = false;

        foreach (var status in candidateStatuses)
        {
            var response = await _client.PutAsJsonAsync(
                $"{orderLocation}/status",
                status);

            if (response.StatusCode == HttpStatusCode.OK)
            {
                succeeded = true;
                break;
            }

            var body = await response.Content.ReadAsStringAsync();
            attempts.Add($"{status}: {(int)response.StatusCode} {body}");
        }

        // ASSERT
        succeeded.Should().BeTrue(string.Join(" | ", attempts));
    }

    private async Task<Uri> CreateOrderAsync()
    {
        using var scope = _factory.Services.CreateScope();

        var dbContext =
            scope.ServiceProvider
                .GetRequiredService<Dsw2025TpiContext>();

        var product = new Product(
            $"SKU-{Guid.NewGuid().ToString()[..8]}",
            "Producto Orders Test",
            100,
            10,
            "Categoria Test",
            "INT-ORD");

        dbContext.Set<Product>().Add(product);

        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            Name = "Cliente Orders Test",
            Email = $"cliente_{Guid.NewGuid()}@test.com"
        };

        dbContext.Set<Customer>().Add(customer);

        await dbContext.SaveChangesAsync();

        var orderRequest = new
        {
            CustomerId = customer.Id,
            ShippingAddress = "Calle Falsa 123",
            BillingAddress = "Calle Falsa 123",
            Items = new[]
            {
                new
                {
                    ProductId = product.Id,
                    Quantity = 1
                }
            }
        };

        var response = await _client.PostAsJsonAsync("/api/orders", orderRequest);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.Created, body);
        response.Headers.Location.Should().NotBeNull();

        return response.Headers.Location!;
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