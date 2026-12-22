using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SSSKL.Application.Features.Orders.Export;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.Orders;

[TestClass]
public class OrderCsvExportJobTests
{
    [TestMethod]
    public async Task StartExport_OnlyStartsOneActiveJobAndStoresCompletedCsv()
    {
        var ordersReady = new TaskCompletionSource<IList<Order>>();
        var orderRepository = Substitute.For<IOrderRepository>();
        orderRepository.GetAllAsync().Returns(ordersReady.Task);
        var sut = CreateSut(orderRepository);

        var first = sut.StartExport("admin");
        var second = sut.StartExport("other-admin");

        first.Started.Should().BeTrue();
        second.Started.Should().BeFalse();
        second.Job.Id.Should().Be(first.Job.Id);

        var order = new Order { Id = Guid.NewGuid(), User = new ApplicationUser { UserName = "jan" }, ProductNaam = "Cola", Amount = 1, Paid = 1.5m };
        ordersReady.SetResult(new List<Order> { order });
        var completed = await WaitForTerminalState(sut, first.Job.Id);

        completed!.Status.Should().Be(CsvExportJobStatus.Completed);
        completed.FileName.Should().StartWith("Orders_Export_");
        completed.CompletedAt.Should().NotBeNull();

        var csv = sut.GetCsv(first.Job.Id);
        csv.Should().NotBeNull();
        Encoding.UTF8.GetString(csv!.Bytes).Should().Contain($"{order.Id},\"jan\"");
        csv.FileName.Should().Be(completed.FileName);
        await orderRepository.Received(1).GetAllAsync();
    }

    [TestMethod]
    public async Task StartExport_WithPeriod_QueriesClubDaysInUtcAndNamesTheFile()
    {
        var orderRepository = Substitute.For<IOrderRepository>();
        orderRepository.GetAllAsync(Arg.Any<DateTime?>(), Arg.Any<DateTime?>()).Returns(new List<Order>());
        var sut = CreateSut(orderRepository);

        var started = sut.StartExport("admin", new OrderCsvExportPeriod(new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30)));
        var completed = await WaitForTerminalState(sut, started.Job.Id);

        completed!.Status.Should().Be(CsvExportJobStatus.Completed);
        completed.FileName.Should().Be("Orders_Export_2026-01-01_2026-06-30.csv");
        completed.From.Should().Be(new DateOnly(2026, 1, 1));
        completed.To.Should().Be(new DateOnly(2026, 6, 30));
        // Midnight in Amsterdam: CET (+1) on 1 January, CEST (+2) on 1 July
        await orderRepository.Received(1).GetAllAsync(
            new DateTime(2025, 12, 31, 23, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 6, 30, 22, 0, 0, DateTimeKind.Utc));
    }

    [TestMethod]
    public async Task RunJob_WhenExportFails_MarksJobFailedAndDoesNotExposeCsv()
    {
        var orderRepository = Substitute.For<IOrderRepository>();
        orderRepository.GetAllAsync().Returns<Task<IList<Order>>>(_ => throw new InvalidOperationException("database down"));
        var sut = CreateSut(orderRepository);

        var started = sut.StartExport("admin");
        var failed = await WaitForTerminalState(sut, started.Job.Id);

        failed!.Status.Should().Be(CsvExportJobStatus.Failed);
        failed.ErrorMessage.Should().Be("database down");
        sut.GetCsv(started.Job.Id).Should().BeNull();
    }

    [TestMethod]
    public async Task Handler_WhenEndIsBeforeStart_ThrowsAndStartsNothing()
    {
        var orderRepository = Substitute.For<IOrderRepository>();
        var job = CreateSut(orderRepository);
        var sut = new StartOrderCsvExportHandler(job);

        var act = async () => await sut.Handle(
            new StartOrderCsvExportCommand("admin", new DateOnly(2026, 5, 2), new DateOnly(2026, 5, 1)), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        await orderRepository.DidNotReceiveWithAnyArgs().GetAllAsync();
    }

    [TestMethod]
    public async Task Handler_PassesThePeriodToTheJob()
    {
        var orderRepository = Substitute.For<IOrderRepository>();
        orderRepository.GetAllAsync(Arg.Any<DateTime?>(), Arg.Any<DateTime?>()).Returns(new List<Order>());
        var sut = new StartOrderCsvExportHandler(CreateSut(orderRepository));

        var result = await sut.Handle(new StartOrderCsvExportCommand("admin", new DateOnly(2026, 5, 1), null), CancellationToken.None);

        result.Started.Should().BeTrue();
        result.Job.From.Should().Be(new DateOnly(2026, 5, 1));
        result.Job.To.Should().BeNull();
        result.Job.FileName.Should().Be("Orders_Export_2026-05-01_eind.csv");
    }

    private static OrderCsvExportJob CreateSut(IOrderRepository orderRepository)
    {
        var provider = Substitute.For<IServiceProvider>();
        provider.GetService(typeof(IOrderRepository)).Returns(orderRepository);
        var scope = Substitute.For<IServiceScope>();
        scope.ServiceProvider.Returns(provider);
        var factory = Substitute.For<IServiceScopeFactory>();
        factory.CreateScope().Returns(scope);

        return new OrderCsvExportJob(factory, Substitute.For<ILogger<OrderCsvExportJob>>());
    }

    private static async Task<CsvExportJobDto?> WaitForTerminalState(OrderCsvExportJob sut, Guid jobId)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var status = sut.GetStatus(jobId);
            if (status?.Status is CsvExportJobStatus.Completed or CsvExportJobStatus.Failed)
                return status;
            await Task.Delay(10);
        }

        return sut.GetStatus(jobId);
    }
}
