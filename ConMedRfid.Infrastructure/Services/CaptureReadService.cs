using ConMedRfid.Core.Gs1;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ConMedRfid.Infrastructure.Services;

public sealed class CaptureReadService
{
    private readonly MongoDbContext _context;
    private readonly PartConfigRepository _partConfigs;
    private readonly ServiceOrderProgrammingService _serviceOrders;
    private readonly ProgrammingRecordRepository _programmingRecords;

    public CaptureReadService(MongoDbContext context)
    {
        _context = context;
        _partConfigs = new PartConfigRepository(context);
        _serviceOrders = new ServiceOrderProgrammingService(context);
        _programmingRecords = new ProgrammingRecordRepository(context);
    }

    public async Task<CaptureReadResult> RegisterManualCaptureAsync(
        RegisterManualCaptureInput input,
        CancellationToken cancellationToken = default)
    {
        var partNumber = RequireText(input.PartNumber, "partNumber");
        var partConfig = await _partConfigs.FindActiveByPartNumberAndModeAsync(
            partNumber,
            ServiceOrderReadingModes.Manual,
            cancellationToken)
            ?? throw new InvalidOperationException("El numero de parte no esta configurado para lectura manual");

        var rfidProgram = partConfig.RfidProgram ?? NormalizeOptional(input.RfidProgram);
        var gtin = partConfig.ExpectedGtin ?? NormalizeOptional(input.Gtin);
        var serviceOrder = await _serviceOrders.ValidateManualAsync(
            input.ServiceOrderId,
            partNumber,
            rfidProgram,
            cancellationToken);

        var rawReference = NormalizeOptional(input.RawReference);
        if (string.IsNullOrWhiteSpace(rawReference)
            || string.Equals(rawReference, "manual", StringComparison.OrdinalIgnoreCase))
        {
            rawReference = serviceOrder.Folio;
        }

        var read = new ManualReadDocument
        {
            ServiceOrderId = input.ServiceOrderId,
            ServiceOrder = serviceOrder.Folio,
            PartNumber = partNumber,
            Lot = NormalizeOptional(input.Lot),
            ManufactureDate = NormalizeOptional(input.ManufactureDate),
            RfidProgram = rfidProgram,
            Gtin = gtin,
            RawReference = rawReference,
            Notes = NormalizeOptional(input.Notes),
            CreatedBy = NormalizeOptional(input.CreatedBy),
            Status = ReadCaptureStatuses.Captured,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        await _context.ManualReads.InsertOneAsync(read, cancellationToken: cancellationToken);

        try
        {
            var programmingRecord = await _programmingRecords.CreateFromManualReadAsync(read, cancellationToken);
            return new CaptureReadResult(
                read.Id,
                programmingRecord.Id,
                ProgrammingRecordModes.Manual,
                programmingRecord.Status);
        }
        catch
        {
            await _context.ManualReads.DeleteOneAsync(
                Builders<ManualReadDocument>.Filter.Eq(document => document.Id, read.Id),
                cancellationToken);
            throw;
        }
    }

    public async Task<SingleScanResolveResult> ResolveSingleScanAsync(
        string rawScan,
        CancellationToken cancellationToken = default)
    {
        var resolvedScan = Gs1Parser.ParseSingleScanReading(RequireText(rawScan, "rawScan"));
        var matchingOrders = await _serviceOrders.ListOpenByGtinAsync(
            resolvedScan.Gtin,
            ServiceOrderReadingModes.SingleScan,
            cancellationToken);

        return new SingleScanResolveResult(
            resolvedScan.RawScan,
            resolvedScan.Gtin,
            resolvedScan.Lot,
            resolvedScan.ManufactureDate,
            matchingOrders);
    }

    public async Task<CaptureReadResult> RegisterSingleScanCaptureAsync(
        RegisterSingleScanCaptureInput input,
        CancellationToken cancellationToken = default)
    {
        var partNumber = RequireText(input.PartNumber, "partNumber");
        var rawScan = RequireText(input.RawScan, "rawScan");
        var partConfig = await _partConfigs.FindActiveByPartNumberAndModeAsync(
            partNumber,
            ServiceOrderReadingModes.SingleScan,
            cancellationToken)
            ?? throw new InvalidOperationException("El numero de parte no esta configurado para single scan");

        SingleScanValidationConfig? validationConfig = null;
        if (!string.IsNullOrWhiteSpace(partConfig.ExpectedGtin)
            || partConfig.ExpectedLotLength is int)
        {
            validationConfig = new SingleScanValidationConfig(
                partConfig.ExpectedGtin,
                partConfig.ExpectedLotLength);
        }

        var resolvedScan = Gs1Parser.ParseSingleScanReading(rawScan, validationConfig);
        var rfidProgram = partConfig.RfidProgram ?? NormalizeOptional(input.RfidProgram);
        var gtin = partConfig.ExpectedGtin ?? resolvedScan.Gtin;

        var serviceOrder = await _serviceOrders.ValidateSingleScanAsync(
            input.ServiceOrderId,
            partNumber,
            rfidProgram,
            resolvedScan.Gtin,
            cancellationToken);

        var read = new SingleScanReadDocument
        {
            ServiceOrderId = input.ServiceOrderId,
            ServiceOrder = serviceOrder.Folio,
            PartNumber = partNumber,
            RawScan = resolvedScan.RawScan,
            Lot = resolvedScan.Lot,
            ManufactureDate = resolvedScan.ManufactureDate,
            RfidProgram = rfidProgram,
            Gtin = gtin,
            Notes = NormalizeOptional(input.Notes),
            CreatedBy = NormalizeOptional(input.CreatedBy),
            Status = ReadCaptureStatuses.Captured,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        await _context.SingleScanReads.InsertOneAsync(read, cancellationToken: cancellationToken);

        try
        {
            var programmingRecord = await _programmingRecords.CreateFromSingleScanReadAsync(read, cancellationToken);
            return new CaptureReadResult(
                read.Id,
                programmingRecord.Id,
                ProgrammingRecordModes.SingleScan,
                programmingRecord.Status);
        }
        catch
        {
            await _context.SingleScanReads.DeleteOneAsync(
                Builders<SingleScanReadDocument>.Filter.Eq(document => document.Id, read.Id),
                cancellationToken);
            throw;
        }
    }

    public async Task<FirstDoubleScanResolveResult> ResolveFirstDoubleScanAsync(
        string firstBarcodeRaw,
        CancellationToken cancellationToken = default)
    {
        var resolvedFirstScan = Gs1Parser.ParseFirstScanBarcode(RequireText(firstBarcodeRaw, "firstBarcodeRaw"));
        var matchingConfigs = await _partConfigs.ListActiveDoubleScanByGtinAsync(
            resolvedFirstScan.Gtin,
            cancellationToken);

        var options = matchingConfigs
            .Select(ToPartConfigOption)
            .ToList();

        var autoSelectedPartConfigId = options.Count == 1 ? options[0].Id : null;

        return new FirstDoubleScanResolveResult(
            resolvedFirstScan.FirstBarcodeRaw,
            resolvedFirstScan.Gtin,
            options,
            autoSelectedPartConfigId);
    }

    public async Task<CaptureReadResult> RegisterDoubleScanCaptureAsync(
        RegisterDoubleScanCaptureInput input,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(input.PartConfigId, out _))
        {
            throw new InvalidOperationException("El partConfigId no es valido");
        }

        var partConfig = await _partConfigs.FindActiveDoubleScanByIdAsync(input.PartConfigId, cancellationToken)
            ?? throw new InvalidOperationException(
                "La configuracion seleccionada no existe o no esta activa para doble lectura");

        var resolvedPartConfig = PartConfigRepository.ResolveDoubleScanConfig(partConfig);
        var parsedReading = Gs1Parser.ParseDoubleScanReading(
            new DoubleScanValidationConfig(resolvedPartConfig.ExpectedGtin, resolvedPartConfig.ExpectedLotLength),
            RequireText(input.FirstBarcodeRaw, "firstBarcodeRaw"),
            RequireText(input.SecondBarcodeRaw, "secondBarcodeRaw"));

        var serviceOrder = await _serviceOrders.ValidateDoubleScanAsync(
            input.ServiceOrderId,
            parsedReading.Gtin,
            resolvedPartConfig.RfidProgram,
            cancellationToken);

        var read = new DoubleScanReadDocument
        {
            ServiceOrderId = input.ServiceOrderId,
            PartConfigId = resolvedPartConfig.PartConfigId,
            ServiceOrder = serviceOrder.Folio,
            PartNumber = resolvedPartConfig.PartNumber,
            RfidProgram = resolvedPartConfig.RfidProgram,
            FirstBarcodeRaw = parsedReading.FirstBarcodeRaw,
            SecondBarcodeRaw = parsedReading.SecondBarcodeRaw,
            FirstScanFields = ToBarcodeFields(parsedReading.FirstScanFields),
            SecondScanFields = ToBarcodeFields(parsedReading.SecondScanFields),
            Gtin = parsedReading.Gtin,
            Lot = parsedReading.Lot,
            ManufactureDate = parsedReading.ManufactureDate,
            RulesApplied = parsedReading.RulesApplied.ToList(),
            Notes = NormalizeOptional(input.Notes),
            CreatedBy = NormalizeOptional(input.CreatedBy),
            Status = ReadCaptureStatuses.Captured,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        await _context.DoubleScanReads.InsertOneAsync(read, cancellationToken: cancellationToken);

        try
        {
            var programmingRecord = await _programmingRecords.CreateFromDoubleScanReadAsync(read, cancellationToken);
            return new CaptureReadResult(
                read.Id,
                programmingRecord.Id,
                ProgrammingRecordModes.DoubleScan,
                programmingRecord.Status);
        }
        catch
        {
            await _context.DoubleScanReads.DeleteOneAsync(
                Builders<DoubleScanReadDocument>.Filter.Eq(document => document.Id, read.Id),
                cancellationToken);
            throw;
        }
    }

    private static DoubleScanPartConfigOption ToPartConfigOption(PartConfigDocument config) =>
        new(
            config.Id,
            config.PartNumber,
            config.Description,
            config.RfidProgram,
            config.ExpectedGtin,
            config.ExpectedLotLength);

    private static Gs1BarcodeFieldsDocument ToBarcodeFields(Gs1Fields fields) =>
        new()
        {
            Ai01 = fields.Ai01,
            Ai10 = fields.Ai10,
            Ai11 = fields.Ai11,
            Ai241 = fields.Ai241,
        };

    private static string RequireText(string? value, string fieldName)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new InvalidOperationException($"El campo {fieldName} es obligatorio");
        }

        return normalized;
    }

    private static string? NormalizeOptional(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }
}
