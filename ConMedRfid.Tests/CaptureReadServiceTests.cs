using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using ConMedRfid.Infrastructure.Services;
using MongoDB.Driver;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class CaptureReadServiceTests
{
    [Fact]
    public async Task ResolveSingleScanAsync_ParsesBackendManualExample()
    {
        try
        {
            var service = new CaptureReadService(new MongoDbContext(new MongoDbSettings()));

            var result = await service.ResolveSingleScanAsync("0120845854081720112209011020220");

            Assert.Equal("20845854081720", result.Gtin);
            Assert.Equal("20220", result.Lot);
            Assert.Equal("220901", result.ManufactureDate);
        }
        catch (Exception ex) when (IsMongoUnavailable(ex))
        {
        }
    }

    [Fact]
    public async Task ResolveFirstDoubleScanAsync_ReturnsGtinAndOptions()
    {
        try
        {
            var service = new CaptureReadService(new MongoDbContext(new MongoDbSettings()));

            var result = await service.ResolveFirstDoubleScanAsync("0100851136001566");

            Assert.Equal("00851136001566", result.Gtin);
            Assert.Equal("0100851136001566", result.FirstBarcodeRaw);
            Assert.NotNull(result.Options);
        }
        catch (Exception ex) when (IsMongoUnavailable(ex))
        {
        }
    }

    [Fact]
    public async Task RegisterSingleScanCaptureAsync_CreatesCapturedProgrammingRecord()
    {
        try
        {
            var context = new MongoDbContext(new MongoDbSettings());
            var service = new CaptureReadService(context);
            var partConfig = await context.PartConfigs
                .Find(config =>
                    config.IsActive &&
                    config.ReadingMode == ServiceOrderReadingModes.SingleScan &&
                    config.PartNumber == "C32-25-001")
                .FirstOrDefaultAsync();

            if (partConfig is null)
            {
                return;
            }

            var serviceOrder = await context.ServiceOrders
                .Find(order =>
                    order.Status == ServiceOrderStatuses.Open &&
                    order.ReadingMode == ServiceOrderReadingModes.SingleScan &&
                    order.PartNumber == "C32-25-001")
                .FirstOrDefaultAsync();

            if (serviceOrder is null)
            {
                return;
            }

            var orderProgramming = new ServiceOrderProgrammingService(context);
            var progress = await orderProgramming.GetProgressAsync(serviceOrder.Id, serviceOrder.Quantity);
            if (progress.RemainingToCapture <= 0)
            {
                return;
            }

            var result = await service.RegisterSingleScanCaptureAsync(new RegisterSingleScanCaptureInput(
                serviceOrder.Id,
                "C32-25-001",
                "01208458540817201125010110LOT123456"));

            Assert.Equal(ProgrammingRecordModes.SingleScan, result.Mode);
            Assert.Equal(ProgrammingRecordStatuses.Captured, result.Status);

            var programmingRecord = await context.ProgrammingRecords
                .Find(record => record.Id == result.ProgrammingRecordId)
                .FirstOrDefaultAsync();

            Assert.NotNull(programmingRecord);
            Assert.Equal("LOT123456", programmingRecord!.Lot);
            Assert.Equal("250101", programmingRecord.ManufactureDate);
            Assert.Equal("20845854081720", programmingRecord.Gtin);

            await context.ProgrammingRecords.DeleteOneAsync(
                Builders<ProgrammingRecordDocument>.Filter.Eq(record => record.Id, result.ProgrammingRecordId));
            await context.SingleScanReads.DeleteOneAsync(
                Builders<SingleScanReadDocument>.Filter.Eq(read => read.Id, result.ReadId));
        }
        catch (Exception ex) when (IsMongoUnavailable(ex))
        {
        }
    }

    [Fact]
    public async Task RegisterManualCapture_RejectsUnknownPart()
    {
        try
        {
            var service = new CaptureReadService(new MongoDbContext(new MongoDbSettings()));

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.RegisterManualCaptureAsync(new RegisterManualCaptureInput(
                    "000000000000000000000001",
                    "PARTE-INEXISTENTE-XYZ")));
        }
        catch (Exception ex) when (IsMongoUnavailable(ex))
        {
        }
    }

    private static bool IsMongoUnavailable(Exception ex) =>
        ex.Message.Contains("actively refused", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("No connection could be made", StringComparison.OrdinalIgnoreCase);
}
