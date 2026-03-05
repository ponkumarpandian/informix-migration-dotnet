using FluentAssertions;
using InformixMigration.Application.Services;
using InformixMigration.Core.DTOs.Customers;
using InformixMigration.Core.DTOs.Orders;
using InformixMigration.Core.Interfaces;
using InformixMigration.Core.Interfaces.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace InformixMigration.Application.Tests;

public class CustomerServiceTests
{
    private readonly Mock<IUnitOfWork> _uowMock = new();
    private readonly Mock<IGcpEventPublisher> _eventsMock = new();
    private readonly Mock<ICustomerRepository> _custRepoMock = new();
    private readonly CustomerService _sut;

    public CustomerServiceTests()
    {
        _uowMock.Setup(u => u.Customers).Returns(_custRepoMock.Object);
        _sut = new CustomerService(_uowMock.Object, _eventsMock.Object,
                                   NullLogger<CustomerService>.Instance);
    }

    [Fact]
    public async Task CreateCustomerAsync_ValidRequest_ReturnsNewId_AndPublishesEvent()
    {
        // Arrange
        var req = new CreateCustomerRequest("Alice", "Morgan",
            "alice@test.com", null, null, null, null, null, "USA");

        _custRepoMock.Setup(r => r.AddAsync(req)).ReturnsAsync(42);
        _uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _eventsMock.Setup(e => e.PublishAsync(It.IsAny<string>(),
            It.IsAny<CustomerInsertedEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _sut.CreateCustomerAsync(req);

        // Assert
        result.Should().Be(42);
        _eventsMock.Verify(
            e => e.PublishAsync("customer-inserted",
                It.Is<CustomerInsertedEvent>(ev => ev.CustomerId == 42 && ev.Email == "alice@test.com"),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _uowMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetCustomerAsync_ExistingId_ReturnsCustomerResponse()
    {
        // Arrange
        var expected = new CustomerResponse(1, "Alice", "Morgan",
            "alice@test.com", null, null, 'A', 1000m, 0);
        _custRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(expected);

        // Act
        var result = await _sut.GetCustomerAsync(1);

        // Assert
        result.Should().NotBeNull();
        result!.CustomerId.Should().Be(1);
        result.Email.Should().Be("alice@test.com");
    }

    [Fact]
    public async Task GetCustomerAsync_NotFound_ReturnsNull()
    {
        _custRepoMock.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((CustomerResponse?)null);
        var result = await _sut.GetCustomerAsync(999);
        result.Should().BeNull();
    }

    [Fact]
    public async Task UpdateStatusAsync_ValidRequest_PublishesEvent()
    {
        _custRepoMock.Setup(r => r.UpdateStatusAsync(1, 'I', "admin")).ReturnsAsync(1);
        _uowMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);
        _eventsMock.Setup(e => e.PublishAsync(It.IsAny<string>(),
            It.IsAny<CustomerStatusChangedEvent>(), default)).Returns(Task.CompletedTask);

        var rows = await _sut.UpdateStatusAsync(1, 'I', "admin");

        rows.Should().Be(1);
        _eventsMock.Verify(
            e => e.PublishAsync("customer-status-changed",
                It.Is<CustomerStatusChangedEvent>(ev => ev.CustomerId == 1 && ev.NewStatus == 'I'),
                default),
            Times.Once);
    }
}

public class OrderServiceTests
{
    private readonly Mock<IUnitOfWork> _uowMock = new();
    private readonly Mock<IGcpEventPublisher> _eventsMock = new();
    private readonly Mock<IOrderRepository> _orderRepoMock = new();
    private readonly OrderService _sut;

    public OrderServiceTests()
    {
        _uowMock.Setup(u => u.Orders).Returns(_orderRepoMock.Object);
        _sut = new OrderService(_uowMock.Object, _eventsMock.Object,
                                NullLogger<OrderService>.Instance);
    }

    [Fact]
    public async Task PlaceOrderAsync_ValidRequest_ReturnsResult_PublishesTwoEvents()
    {
        // Arrange
        var req = new PlaceOrderRequest(1, "CREDIT", null, "WH-EAST", null,
            [new OrderLineRequest(1, 2)]);

        var spResult = new PlaceOrderResponse(100, 1799.98m, 0m, 157.50m, 1967.47m);

        _uowMock.Setup(u => u.BeginTransactionAsync(default)).Returns(Task.CompletedTask);
        _uowMock.Setup(u => u.CommitAsync(default)).Returns(Task.CompletedTask);
        _uowMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);
        _orderRepoMock.Setup(r => r.PlaceOrderAsync(req)).ReturnsAsync(spResult);
        _eventsMock.Setup(e => e.PublishAsync(It.IsAny<string>(), It.IsAny<object>(), default))
                   .Returns(Task.CompletedTask);

        // Act
        var result = await _sut.PlaceOrderAsync(req);

        // Assert
        result.OrderId.Should().Be(100);
        result.Total.Should().Be(1967.47m);

        _eventsMock.Verify(e => e.PublishAsync("order-placed",
            It.IsAny<OrderPlacedEvent>(), default), Times.Once);
        _eventsMock.Verify(e => e.PublishAsync("order-items-added",
            It.IsAny<OrderItemsAddedEvent>(), default), Times.Once);
    }

    [Fact]
    public async Task PlaceOrderAsync_WhenRepositoryThrows_RollsBack()
    {
        // Arrange
        var req = new PlaceOrderRequest(1, "CREDIT", null, "WH-EAST", null,
            [new OrderLineRequest(1, 2)]);

        _uowMock.Setup(u => u.BeginTransactionAsync(default)).Returns(Task.CompletedTask);
        _uowMock.Setup(u => u.RollbackAsync(default)).Returns(Task.CompletedTask);
        _orderRepoMock.Setup(r => r.PlaceOrderAsync(req))
                      .ThrowsAsync(new InvalidOperationException("Insufficient stock"));

        // Act & Assert
        await _sut.Invoking(s => s.PlaceOrderAsync(req))
            .Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*stock*");

        _uowMock.Verify(u => u.RollbackAsync(default), Times.Once);
        _eventsMock.Verify(e => e.PublishAsync(It.IsAny<string>(), It.IsAny<object>(), default),
            Times.Never);
    }
}
