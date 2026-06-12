using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Core.Catalog;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop.Views;

public partial class CatalogAdminView : UserControl
{
    private readonly PartConfigManagementService _parts = AppServices.PartConfigManagement;
    private readonly GtinCatalogService _gtins = AppServices.GtinCatalog;
    private readonly RfidProgramCatalogService _rfidPrograms = AppServices.RfidProgramCatalog;
    private readonly ReportResponsiblesService _reportResponsibles = AppServices.ReportResponsibles;
    private readonly ResponsibleCatalogService _responsibles = AppServices.ResponsibleCatalog;
    private readonly PrintInterruptionCatalogService _interruptions = AppServices.PrintInterruptionCatalog;

    private string? _selectedPartId;
    private string? _selectedGtinId;
    private string? _selectedRfidProgramId;
    private string? _selectedResponsibleId;
    private string? _copySourcePartNumber;

    public CatalogAdminView()
    {
        InitializeComponent();
        PartModeFilterCombo.ItemsSource = new[] { "Todos", "manual", "single_scan", "double_scan" };
        PartModeFilterCombo.SelectedIndex = 0;
        PartReadingModeCombo.ItemsSource = new[]
        {
            ServiceOrderReadingModes.Manual,
            ServiceOrderReadingModes.SingleScan,
            ServiceOrderReadingModes.DoubleScan,
        };
        PartReadingModeCombo.SelectedIndex = 0;
        ResponsibleAreaCombo.ItemsSource = new[] { ResponsibleAreas.Manufactura, ResponsibleAreas.Calidad };
        ResponsibleAreaCombo.SelectedIndex = 0;
    }

    private async void CatalogAdminView_Loaded(object sender, RoutedEventArgs e) =>
        await ReloadAllAsync();

    private async Task ReloadAllAsync()
    {
        await ReloadCatalogCombosAsync();
        await ReloadPartsAsync();
        await ReloadGtinsAsync();
        await ReloadRfidProgramsAsync();
        await ReloadReportResponsiblesAsync();
        await ReloadResponsiblesAsync();
        await ReloadInterruptionsAsync();
    }

    private async Task ReloadCatalogCombosAsync()
    {
        var gtins = await _gtins.ListAsync(isActive: true);
        var programs = await _rfidPrograms.ListAsync(isActive: true);
        PartExpectedGtinCombo.ItemsSource = gtins;
        PartExpectedGtinCombo.DisplayMemberPath = nameof(GtinDocument.Value);
        PartRfidProgramCombo.ItemsSource = programs;
        PartRfidProgramCombo.DisplayMemberPath = nameof(RfidProgramDocument.Value);
    }

    private async void ReloadParts_Click(object sender, RoutedEventArgs e) =>
        await ReloadPartsAsync();

    private async void PartModeFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
        {
            await ReloadPartsAsync();
        }
    }

    private async Task ReloadPartsAsync()
    {
        var mode = PartModeFilterCombo.SelectedItem as string;
        var filters = new PartConfigListFilters(
            ReadingMode: mode is "Todos" or null ? null : mode);
        PartConfigsGrid.ItemsSource = await _parts.ListAsync(filters);
    }

    private void PartConfigsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PartConfigsGrid.SelectedItem is not PartConfigDocument config)
        {
            _selectedPartId = null;
            return;
        }

        _selectedPartId = config.Id;
        _copySourcePartNumber = null;
        PartNumberTextBox.Text = config.PartNumber;
        PartDescriptionTextBox.Text = config.Description ?? string.Empty;
        PartReadingModeCombo.SelectedItem = config.ReadingMode;
        PartRfidProgramCombo.Text = config.RfidProgram ?? string.Empty;
        PartExpectedGtinCombo.Text = config.ExpectedGtin ?? string.Empty;
        PartExpectedLotLengthTextBox.Text = config.ExpectedLotLength?.ToString() ?? string.Empty;
        PartIsActiveCheckBox.IsChecked = config.IsActive;
    }

    private PartConfigMutationInput BuildPartMutationInput()
    {
        var rfid = PartRfidProgramCombo.Text.Trim();
        var gtin = PartExpectedGtinCombo.Text.Trim();
        return new PartConfigMutationInput(
            PartNumberTextBox.Text,
            PartDescriptionTextBox.Text,
            PartReadingModeCombo.SelectedItem as string ?? ServiceOrderReadingModes.Manual,
            string.IsNullOrWhiteSpace(rfid) ? null : rfid,
            string.IsNullOrWhiteSpace(gtin) ? null : gtin,
            CatalogValidation.NormalizePositiveInteger(PartExpectedLotLengthTextBox.Text, "expectedLotLength"),
            PartIsActiveCheckBox.IsChecked == true);
    }

    private async void CreatePart_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_copySourcePartNumber)
                && string.Equals(PartNumberTextBox.Text.Trim(), _copySourcePartNumber, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Cambia el numero de parte para guardar la copia.");
            }

            await _parts.CreateAsync(BuildPartMutationInput());
            _copySourcePartNumber = null;
            await ReloadPartsAsync();
            await ReloadCatalogCombosAsync();
            SetStatus("Part number creado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void SavePart_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedPartId))
        {
            SetStatus("Selecciona un part number.", Brushes.DarkRed);
            return;
        }

        try
        {
            await _parts.UpdateAsync(_selectedPartId, BuildPartMutationInput());
            await ReloadPartsAsync();
            await ReloadCatalogCombosAsync();
            SetStatus("Part number actualizado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private void CopyPart_Click(object sender, RoutedEventArgs e)
    {
        if (PartConfigsGrid.SelectedItem is not PartConfigDocument config)
        {
            SetStatus("Selecciona un part number para copiar.", Brushes.DarkRed);
            return;
        }

        _selectedPartId = null;
        _copySourcePartNumber = config.PartNumber;
        PartNumberTextBox.Text = $"{config.PartNumber}_COPY";
        SetStatus($"Copiando {config.PartNumber}. Cambia el numero y pulsa Crear.", Brushes.Black);
    }

    private async void DeactivatePart_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedPartId))
        {
            return;
        }

        try
        {
            await _parts.DeactivateAsync(_selectedPartId);
            await ReloadPartsAsync();
            SetStatus("Part number desactivado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void DeletePart_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedPartId))
        {
            return;
        }

        if (MessageBox.Show(
                "Eliminar permanentemente este part number?",
                "Confirmar",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            await _parts.DeletePermanentAsync(_selectedPartId);
            _selectedPartId = null;
            await ReloadPartsAsync();
            SetStatus("Part number eliminado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task ReloadGtinsAsync() =>
        GtinsGrid.ItemsSource = await _gtins.ListAsync();

    private void GtinsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GtinsGrid.SelectedItem is not GtinDocument gtin)
        {
            _selectedGtinId = null;
            return;
        }

        _selectedGtinId = gtin.Id;
        GtinValueTextBox.Text = gtin.Value;
        GtinIsActiveCheckBox.IsChecked = gtin.IsActive;
    }

    private async void CreateGtin_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _gtins.CreateAsync(new GtinMutationInput(GtinValueTextBox.Text, GtinIsActiveCheckBox.IsChecked == true));
            await ReloadGtinsAsync();
            await ReloadCatalogCombosAsync();
            SetStatus("GTIN creado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void SaveGtin_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedGtinId))
        {
            return;
        }

        try
        {
            await _gtins.UpdateAsync(
                _selectedGtinId,
                new GtinMutationInput(GtinValueTextBox.Text, GtinIsActiveCheckBox.IsChecked == true));
            await ReloadGtinsAsync();
            await ReloadCatalogCombosAsync();
            SetStatus("GTIN actualizado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void DeactivateGtin_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedGtinId))
        {
            return;
        }

        try
        {
            await _gtins.DeactivateAsync(_selectedGtinId);
            await ReloadGtinsAsync();
            SetStatus("GTIN desactivado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task ReloadRfidProgramsAsync() =>
        RfidProgramsGrid.ItemsSource = await _rfidPrograms.ListAsync();

    private void RfidProgramsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RfidProgramsGrid.SelectedItem is not RfidProgramDocument program)
        {
            _selectedRfidProgramId = null;
            return;
        }

        _selectedRfidProgramId = program.Id;
        RfidProgramValueTextBox.Text = program.Value;
        RfidProgramIsActiveCheckBox.IsChecked = program.IsActive;
    }

    private async void CreateRfidProgram_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _rfidPrograms.CreateAsync(new RfidProgramMutationInput(
                RfidProgramValueTextBox.Text,
                RfidProgramIsActiveCheckBox.IsChecked == true));
            await ReloadRfidProgramsAsync();
            await ReloadCatalogCombosAsync();
            SetStatus("RFID program creado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void SaveRfidProgram_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedRfidProgramId))
        {
            return;
        }

        try
        {
            await _rfidPrograms.UpdateAsync(
                _selectedRfidProgramId,
                new RfidProgramMutationInput(
                    RfidProgramValueTextBox.Text,
                    RfidProgramIsActiveCheckBox.IsChecked == true));
            await ReloadRfidProgramsAsync();
            await ReloadCatalogCombosAsync();
            SetStatus("RFID program actualizado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void DeactivateRfidProgram_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedRfidProgramId))
        {
            return;
        }

        try
        {
            await _rfidPrograms.DeactivateAsync(_selectedRfidProgramId);
            await ReloadRfidProgramsAsync();
            SetStatus("RFID program desactivado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task ReloadReportResponsiblesAsync()
    {
        var settings = await _reportResponsibles.GetSettingsAsync();
        ReportManufacturingTextBox.Text = settings.ManufacturingRepresentativeName;
        ReportQualityTextBox.Text = settings.QualityRepresentativeName;
    }

    private async void SaveReportResponsibles_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _reportResponsibles.UpdateSettingsAsync(
                ReportManufacturingTextBox.Text,
                ReportQualityTextBox.Text);
            SetStatus("Responsables de reporte guardados.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task ReloadResponsiblesAsync() =>
        ResponsiblesGrid.ItemsSource = await _responsibles.ListAsync();

    private void ResponsiblesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ResponsiblesGrid.SelectedItem is not ResponsibleDocument responsible)
        {
            _selectedResponsibleId = null;
            return;
        }

        _selectedResponsibleId = responsible.Id;
        ResponsibleNameTextBox.Text = responsible.Name;
        ResponsibleAreaCombo.SelectedItem = responsible.Area;
    }

    private async void CreateResponsible_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _responsibles.CreateAsync(new ResponsibleMutationInput(
                ResponsibleNameTextBox.Text,
                ResponsibleAreaCombo.SelectedItem as string ?? ResponsibleAreas.Manufactura));
            await ReloadResponsiblesAsync();
            SetStatus("Responsable creado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void SaveResponsible_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedResponsibleId))
        {
            return;
        }

        try
        {
            await _responsibles.UpdateAsync(
                _selectedResponsibleId,
                new ResponsibleMutationInput(
                    ResponsibleNameTextBox.Text,
                    ResponsibleAreaCombo.SelectedItem as string ?? ResponsibleAreas.Manufactura));
            await ReloadResponsiblesAsync();
            SetStatus("Responsable actualizado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void ToggleResponsible_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedResponsibleId))
        {
            return;
        }

        try
        {
            await _responsibles.ToggleStatusAsync(_selectedResponsibleId);
            await ReloadResponsiblesAsync();
            SetStatus("Estado del responsable actualizado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void DeleteResponsible_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedResponsibleId))
        {
            return;
        }

        try
        {
            await _responsibles.DeleteAsync(_selectedResponsibleId);
            _selectedResponsibleId = null;
            await ReloadResponsiblesAsync();
            SetStatus("Responsable eliminado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task ReloadInterruptionsAsync() =>
        InterruptionsGrid.ItemsSource = await _interruptions.ListAsync();

    private async void CreateInterruption_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _interruptions.CreateAsync(InterruptionTitleTextBox.Text);
            InterruptionTitleTextBox.Text = string.Empty;
            await ReloadInterruptionsAsync();
            SetStatus("Interrupcion creada.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void DeleteInterruption_Click(object sender, RoutedEventArgs e)
    {
        if (InterruptionsGrid.SelectedItem is not PrintInterruptionDocument interruption)
        {
            return;
        }

        try
        {
            await _interruptions.DeleteAsync(interruption.Id);
            await ReloadInterruptionsAsync();
            SetStatus("Interrupcion eliminada.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private void SetStatus(string message, Brush foreground)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = foreground;
    }
}
