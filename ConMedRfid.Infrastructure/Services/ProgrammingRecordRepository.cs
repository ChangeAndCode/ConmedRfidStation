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

    public async Task<bool> ExistsProgrammedOrVerifiedByTagIdAsync(
        string tagId,
        CancellationToken cancellationToken = default)
    {
        var normalizedTagId = NormalizeTagId(tagId);
        if (normalizedTagId.Length == 0)
        {
            return false;
        }

        var records = await _context.ProgrammingRecords
            .Find(record =>
                record.Status == ProgrammingRecordStatuses.Programmed
                || record.Status == ProgrammingRecordStatuses.Verified)
            .ToListAsync(cancellationToken);

        return records.Any(record => TagIdMatches(record, normalizedTagId));
    }

    public async Task<ProgrammingRecordDocument?> FindProgrammedOrVerifiedByTagIdAsync(
        string tagId,
        CancellationToken cancellationToken = default)
    {
        var normalizedTagId = NormalizeTagId(tagId);
        if (normalizedTagId.Length == 0)
        {
            return null;
        }

        var records = await _context.ProgrammingRecords
            .Find(record =>
                record.Status == ProgrammingRecordStatuses.Programmed
                || record.Status == ProgrammingRecordStatuses.Verified)
            .ToListAsync(cancellationToken);

        return records.FirstOrDefault(record => TagIdMatches(record, normalizedTagId));
    }

    public async Task EnsureTagAvailableForProgrammingAsync(
        string tagId,
        string serviceOrderId,
        string? tagAuthCodeFromChip = null,
        CancellationToken cancellationToken = default)
    {
        var existing = await FindProgrammedOrVerifiedByTagIdAsync(tagId, cancellationToken);
        if (existing is null)
        {
            return;
        }

        if (string.Equals(existing.ServiceOrderId, serviceOrderId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Esta etiqueta RFID ya fue programada anteriormente. Use otra etiqueta."
                + ResolveBfcAuthCodeSuffix(tagAuthCodeFromChip, existing));
        }

        throw new InvalidOperationException(
            $"Esta etiqueta ya pertenece a la orden {ResolveServiceOrderLabel(existing)}. Use otra etiqueta."
            + ResolveBfcAuthCodeSuffix(tagAuthCodeFromChip, existing));
    }

    public async Task EnsureTagBelongsToActiveServiceOrderForVerificationAsync(
        string tagId,
        string serviceOrderId,
        string activeOrderFolio,
        CancellationToken cancellationToken = default)
    {
        var existing = await FindProgrammedOrVerifiedByTagIdAsync(tagId, cancellationToken);
        if (existing is null
            || string.Equals(existing.ServiceOrderId, serviceOrderId, StringComparison.Ordinal))
        {
            return;
        }

        throw new InvalidOperationException(
            $"Esta etiqueta pertenece a la orden {ResolveServiceOrderLabel(existing)}, no a la orden activa {activeOrderFolio}.");
    }

    private static string ResolveServiceOrderLabel(ProgrammingRecordDocument record) =>
        string.IsNullOrWhiteSpace(record.ServiceOrderFolio)
            ? record.ServiceOrderId ?? "otra orden"
            : record.ServiceOrderFolio.Trim();

    private static string ResolveBfcAuthCodeSuffix(
        string? tagAuthCodeFromChip,
        ProgrammingRecordDocument? record)
    {
        var authCode = tagAuthCodeFromChip;
        if (string.IsNullOrWhiteSpace(authCode) && record is not null)
        {
            authCode = record.ProgrammingData?.Rfid?.AuthCode;
            if (string.IsNullOrWhiteSpace(authCode)
                && !string.IsNullOrWhiteSpace(record.VerificationData?.RfidPayloadText))
            {
                authCode = LegacyTagCodec.DecodePayload(record.VerificationData.RfidPayloadText).AuthCode;
            }
        }

        return string.IsNullOrWhiteSpace(authCode)
            ? string.Empty
            : $" BFC Auth Code: {authCode.Trim().ToUpperInvariant()}.";
    }

    public async Task<bool> IsTagVerifiedAsync(
        string tagId,
        CancellationToken cancellationToken = default)
    {
        var normalizedTagId = NormalizeTagId(tagId);
        if (normalizedTagId.Length == 0)
        {
            return false;
        }

        var records = await _context.ProgrammingRecords
            .Find(record => record.Status == ProgrammingRecordStatuses.Verified)
            .ToListAsync(cancellationToken);

        return records.Any(record => TagIdMatches(record, normalizedTagId));
    }

    public async Task<ProgrammingRecordDocument?> FindProgrammedByTagIdForServiceOrderAsync(
        string tagId,
        string serviceOrderId,
        CancellationToken cancellationToken = default)
    {
        var normalizedTagId = NormalizeTagId(tagId);
        if (normalizedTagId.Length == 0)
        {
            return null;
        }

        var records = await _context.ProgrammingRecords
            .Find(record =>
                record.ServiceOrderId == serviceOrderId
                && record.Status == ProgrammingRecordStatuses.Programmed)
            .ToListAsync(cancellationToken);

        return records.FirstOrDefault(record => TagIdMatches(record, normalizedTagId));
    }

    public async Task<ProgrammingRecordDocument> CompleteProgrammingAsync(
        CompleteProgrammingRecordInput input,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(input.ServiceOrderId))
        {
            await EnsureTagAvailableForProgrammingAsync(
                input.TagId,
                input.ServiceOrderId,
                cancellationToken: cancellationToken);
        }
        else if (await ExistsProgrammedOrVerifiedByTagIdAsync(input.TagId, cancellationToken))
        {
            throw new InvalidOperationException(
                "Esta etiqueta RFID ya fue programada anteriormente. Use otra etiqueta.");
        }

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
        var existing = await FindByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("El registro de programacion no existe");

        if (existing.Status == ProgrammingRecordStatuses.Verified)
        {
            throw new InvalidOperationException("Esta etiqueta ya fue verificada anteriormente.");
        }

        if (verification?.TagId is { Length: > 0 } tagId
            && await IsTagVerifiedAsync(tagId, cancellationToken))
        {
            throw new InvalidOperationException("Esta etiqueta ya fue verificada anteriormente.");
        }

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

    private static string NormalizeTagId(string tagId) =>
        tagId
            .Replace(":", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Trim()
            .ToUpperInvariant();

    private static bool TagIdMatches(ProgrammingRecordDocument record, string normalizedTagId)
    {
        var programmedTagId = record.ProgrammingData?.Rfid?.TagId;
        if (!string.IsNullOrWhiteSpace(programmedTagId)
            && NormalizeTagId(programmedTagId) == normalizedTagId)
        {
            return true;
        }

        var verifiedTagId = record.VerificationData?.TagId;
        return !string.IsNullOrWhiteSpace(verifiedTagId)
            && NormalizeTagId(verifiedTagId) == normalizedTagId;
    }
}
