; CONMED RFID — Instalador de planta (Inno Setup 6)
; Compilar: installer\build.ps1  (o ISCC.exe installer\ConMedRfid.iss)

#define AppName "CONMED RFID"
#define AppVersion "1.0.0"
#define AppPublisher "CONMED"
#define AppExeName "conmedRfidDesktop.exe"
#define SeedToolExeName "ProductionSeedTool.exe"

[Setup]
AppId={{A4B8C2E1-9F3D-4A6B-8C1E-2D5F7A9B3C4E}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\CONMED RFID
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir=output
OutputBaseFilename=CONMED-RFID-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
Source: "staging\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autodesktop}\CONMED RFID Escritura"; Filename: "{app}\{#AppExeName}"; Parameters: "--station write"; Tasks: desktopicon; Check: IsWriteStation
Name: "{autodesktop}\CONMED RFID Verificacion"; Filename: "{app}\{#AppExeName}"; Parameters: "--station verify"; Tasks: desktopicon; Check: IsVerifyStation
Name: "{group}\CONMED RFID Escritura"; Filename: "{app}\{#AppExeName}"; Parameters: "--station write"; Check: IsWriteStation
Name: "{group}\CONMED RFID Verificacion"; Filename: "{app}\{#AppExeName}"; Parameters: "--station verify"; Check: IsVerifyStation

[Tasks]
Name: "desktopicon"; Description: "Crear acceso directo en el escritorio"; GroupDescription: "Accesos directos:"; Flags: checkedonce

[Code]
var
  StationPage: TWizardPage;
  StationDescriptionLabel: TNewStaticText;
  WriteStationRadio: TNewRadioButton;
  VerifyStationRadio: TNewRadioButton;
  IsWriteStationChoice: Boolean;

function IsWriteStation: Boolean;
begin
  Result := IsWriteStationChoice;
end;

function IsVerifyStation: Boolean;
begin
  Result := not IsWriteStationChoice;
end;

procedure StationRadioClick(Sender: TObject);
begin
  IsWriteStationChoice := WriteStationRadio.Checked;
end;

procedure InitializeWizard;
begin
  IsWriteStationChoice := True;

  StationPage := CreateCustomPage(
    wpSelectDir,
    'Tipo de estacion',
    'Seleccione el rol de esta computadora en planta.');

  StationDescriptionLabel := TNewStaticText.Create(StationPage);
  StationDescriptionLabel.Parent := StationPage.Surface;
  StationDescriptionLabel.Caption :=
    'Escritura: MongoDB local, programacion RFID y seed de catalogo.' + #13#10 +
    'Verificacion: se conecta al MongoDB de la PC de escritura.';
  StationDescriptionLabel.AutoSize := True;
  StationDescriptionLabel.Top := 0;
  StationDescriptionLabel.Width := StationPage.SurfaceWidth;

  WriteStationRadio := TNewRadioButton.Create(StationPage);
  WriteStationRadio.Parent := StationPage.Surface;
  WriteStationRadio.Caption := 'Estacion de escritura (programacion)';
  WriteStationRadio.Top := ScaleY(56);
  WriteStationRadio.Width := StationPage.SurfaceWidth;
  WriteStationRadio.Checked := True;
  WriteStationRadio.OnClick := @StationRadioClick;

  VerifyStationRadio := TNewRadioButton.Create(StationPage);
  VerifyStationRadio.Parent := StationPage.Surface;
  VerifyStationRadio.Caption := 'Estacion de verificacion';
  VerifyStationRadio.Top := ScaleY(84);
  VerifyStationRadio.Width := StationPage.SurfaceWidth;
  VerifyStationRadio.OnClick := @StationRadioClick;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = StationPage.ID then
  begin
    IsWriteStationChoice := WriteStationRadio.Checked;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
  SeedToolPath: String;
begin
  if CurStep = ssPostInstall then
  begin
    if IsWriteStationChoice then
    begin
      SeedToolPath := ExpandConstant('{app}\{#SeedToolExeName}');
      if FileExists(SeedToolPath) then
      begin
        if not Exec(
          SeedToolPath,
          'import --seed-dir "' + ExpandConstant('{app}\seed-data') + '"',
          ExpandConstant('{app}'),
          SW_HIDE,
          ewWaitUntilTerminated,
          ResultCode) then
        begin
          MsgBox(
            'No se pudo ejecutar el seed de catalogo. Verifique que MongoDB este instalado y en ejecucion.',
            mbError,
            MB_OK);
        end
        else if ResultCode <> 0 then
        begin
          MsgBox(
            'El seed de catalogo fallo (codigo ' + IntToStr(ResultCode) + '). ' +
            'Verifique que MongoDB este activo en esta PC.',
            mbError,
            MB_OK);
        end;
      end;
    end;
  end;
end;

[Messages]
spanish.WelcomeLabel2=Esto instalara [name/ver] en su computadora.%n%nPaso previo en PC de escritura: instale MongoDB desde el MSI incluido en la USB.
