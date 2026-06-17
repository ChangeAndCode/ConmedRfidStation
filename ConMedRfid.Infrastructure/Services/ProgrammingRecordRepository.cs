using ConMedRfid.Core.Legacy;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed record CompleteProgrammingRecordInput(
    string? ExistingRecordId,
    string BackendPartNumber,
    string LegacyRfidPartNumber,
    string? PartConfigId,
    string? ServiceOrderId,
    string? ServiceOrderFolio,
    string Lot,
    string ManufactureDate,
    string TagId,
    string AuthCode,
    string PayloadHex,
    string SerialPortPath);

public sealed class ProgrammingRecordRepository
{
    private readonly MongoDbContext _context;

    public ProgrammingRecordRepository(MongoDbContext context)
    {
        _context = context;
    }

    public async Task<List<ProgrammingRecordDocument>> ListCapturedAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.ProgrammingRecords
            .Find(record => record.Status == ProgrammingRecordStatuses.Captured)
            .SortByDescending(record => record.CreatedAt)
            .Limit(100)
            .ToListAsync(cancellationToken);
    }

    public async Task<ProgrammingRecordDocument?> FindByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        return await _context.ProgrammingRecords
            .Find(record => record.Id == id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ProgrammingRecordDocument> CompleteProgrammingAsync(
        CompleteProgrammingRecordInput input,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var programmingData = new ProgrammingExecutionDocument
        {
            Connection = new ProgrammingConnectionDocument
            {
                Method = "serial_port",
                SerialPortPath = input.SerialPortPath,
            },
            Rfid = new ProgrammingRfidDocument
            {
                AuthCode = input.AuthCode,
                BackendPartNumber = input.BackendPartNumber,
                LegacyRfidPartNumber = input.LegacyRfidPartNumber,
                PayloadHex = input.PayloadHex,
                TagByteLength = LegacyTagLayout.TotalBytes,
                TagId = input.TagId,
            },
        };

        if (!string.IsNullOrWhiteSpace(input.ExistingRecordId))
        {
            var update = Builders<ProgrammingRecordDocument>.Update
                .Set(record => record.Status, ProgrammingRecordStatuses.Programmed)
                .Set(record => record.ProgrammedAt, now)
                .Set(record => record.ProgrammingData, programmingData)
                .Set(record => record.Lot, input.Lot)
                .Set(record => record.ManufactureDate, input.ManufactureDate)
                .Set(record => record.UpdatedAt, now);

            await _context.ProgrammingRecords.UpdateOneAsync(
                record => record.Id == input.ExistingRecordId,
                update,
                cancellationToken: cancellationToken);

            return (await FindByIdAsync(input.ExistingRecordId, cancellationToken))!;
        }

        var document = new ProgrammingRecordDocument
        {
            Mode = "manual",
            SourceType = "manual_read",
            SourceReadId = ObjectId.GenerateNewId().ToString(),
            ServiceOrderId = input.ServiceOrderId,
            ServiceOrderFolio = input.ServiceOrderFolio,
            PartConfigId = input.PartConfigId,
            PartNumber = input.BackendPartNumber,
            Lot = input.Lot,
            ManufactureDate = input.ManufactureDate,
            Status = ProgrammingRecordStatuses.Programmed,
            ProgrammedAt = now,
            ProgrammingData = programmingData,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _context.ProgrammingRecords.InsertOneAsync(document, cancellationToken: cancellationToken);
        return document;
    }

    public async Task<ProgrammingRecordDocument> CreateFromManualReadAsync(
        ManualReadDocument read,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var document = new ProgrammingRecordDocument
        {
            Mode = ProgrammingRecordModes.Manual,
            SourceType = ProgrammingRecordSourceTypes.ManualRead,
            SourceReadId = read.Id,
            ServiceOrderId = read.ServiceOrderId,
            ServiceOrderFolio = read.ServiceOrder,
            PartNumber = read.PartNumber,
            RfidProgram = read.RfidProgram,
            Gtin = read.Gtin,
            Lot = read.Lot,
            ManufactureDate = read.ManufactureDate,
            RawSourceData = string.IsNullOrWhiteSpace(read.RawReference)
                ? new ProgrammingRawSourceDocument()
                : new ProgrammingRawSourceDocument { RawReference = read.RawReference },
            Notes = read.Notes,
            CreatedBy = read.CreatedBy,
            Status = read.Status,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _context.ProgrammingRecords.InsertOneAsync(document, cancellationToken: cancellationToken);
        return document;
    }

    public async Task<ProgrammingRecordDocument> CreateFromSingleScanReadAsync(
        SingleScanReadDocument read,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var document = new ProgrammingRecordDocument
        {
            Mode = ProgrammingRecordModes.SingleScan,
            SourceType = ProgrammingRecordSourceTypes.SingleScanRead,
            SourceReadId = read.Id,
            ServiceOrderId = read.ServiceOrderId,
            ServiceOrderFolio = read.ServiceOrder,
            PartNumber = read.PartNumber,
            RfidProgram = read.RfidProgram,
            Gtin = read.Gtin,
            Lot = read.Lot,
            ManufactureDate = read.ManufactureDate,
            RawSourceData = new ProgrammingRawSourceDocument { RawScan = read.RawScan.Trim() },
            Notes = read.Notes,
            CreatedBy = read.CreatedBy,
            Status = read.Status,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _context.ProgrammingRecords.InsertOneAsync(document, cancellationToken: cancellationToken);
        return document;
    }

    public async Task<ProgrammingRecordDocument> CreateFromDoubleScanReadAsync(
        DoubleScanReadDocument read,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var document = new ProgrammingRecordDocument
        {
            Mode = ProgrammingRecordModes.DoubleScan,
            SourceType = ProgrammingRecordSourceTypes.DoubleScanRead,
            SourceReadId = read.Id,
            ServiceOrderId = read.ServiceOrderId,
            ServiceOrderFolio = read.ServiceOrder,
            PartConfigId = read.PartConfigId,
            PartNumber = read.PartNumber,
            RfidProgram = read.RfidProgram,
            Gtin = read.Gtin,
            Lot = read.Lot,
            ManufactureDate = read.ManufactureDate,
            RawSourceData = new ProgrammingRawSourceDocument
            {
                FirstBarcodeRaw = read.FirstBarcodeRaw.Trim(),
                SecondBarcodeRaw = read.SecondBarcodeRaw.Trim(),
            },
            Notes = read.Notes,
            CreatedBy = read.CreatedBy,
            Status = read.Status,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _context.ProgrammingRecords.InsertOneAsync(document, cancellationToken: cancellationToken);
        return document;
    }

    public async Task<ProgrammingRecordDocument?> FindLatestCapturedForServiceOrderAsync(
        string serviceOrderId,
        CancellationToken cancellationToken = default) =>
        await _context.ProgrammingRecords
            .Find(record =>
                record.ServiceOrderId == serviceOrderId &&
                record.Status == ProgrammingRecordStatuses.Captured)
            .SortByDescending(record => record.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<List<ProgrammingRecordDocument>> ListProgrammedByServiceOrderAsync(
        string serviceOrderId,
        CancellationToken cancellationToken = default) =>
        await _context.ProgrammingRecords
            .Find(record =>
                record.ServiceOrderId == serviceOrderId &&
                record.Status == ProgrammingRecordStatuses.Programmed)
            .SortByDescending(record => record.ProgrammedAt)
            .ThenByDescending(record => record.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<List<ProgrammingRecordDocument>> ListVerifiedByServiceOrderAsync(
        string serviceOrderId,
        CancellationToken cancellationToken = default) =>
        await _context.ProgrammingRecords
            .Find(record =>
                record.ServiceOrderId == serviceOrderId &&
                record.Status == ProgrammingRecordStatuses.Verified)
            .SortBy(record => record.CreatedAt)
            .ThenBy(record => record.VerifiedAt)
            .ToListAsync(cancellationToken);

    public async Task MarkVerifiedAsync(
        string id,
        ProgrammingVerificationDocument? verification = null,
        CancellationToken cancellationToken = default)
    {
        var update = Builders<ProgrammingRecordDocument>.Update
            .Set(record => record.Status, ProgrammingRecordStatuses.Verified)
            .Set(record => record.VerifiedAt, DateTime.UtcNow)
            .Set(record => record.UpdatedAt, DateTime.UtcNow)
            .Set(record => record.VerificationMatchedBy, verification is null ? null : "rfid_tag");

        if (verification is not null)
        {
            update = update.Set(record => record.VerificationData, verification);
        }

        await _context.ProgrammingRecords.UpdateOneAsync(
            record => record.Id == id,
            update,
            cancellationToken: cancellationToken);
    }
}
