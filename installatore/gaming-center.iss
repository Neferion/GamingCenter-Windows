; Il programma di installazione di Gaming Center, per Inno Setup 6.7.
; Si costruisce su Windows, dopo aver pubblicato il programma in una cartella:
;   dotnet publish src/App -c Release -o consegna/programma
;   ISCC /DVersione=0.3 installatore\gaming-center.iss

#ifndef Versione
  #error Manca la versione: ISCC /DVersione=0.3
#endif
#define Id "Neferion.GamingCenter"

[Setup]
AppId={{8B8ED0E1-A829-4798-BE78-AAC7CCA60605}
AppName=Gaming Center
AppVersion={#Versione}
AppVerName=Gaming Center {#Versione}
AppPublisher=Neferion & Claude AI
AppCopyright=Fatto da Neferion & Claude AI
AppComments=I tuoi giochi, i programmi per giocare e gli assistenti IA in una finestra sola.
VersionInfoVersion={#Versione}
VersionInfoDescription=Installazione di Gaming Center
; Solo per chi lo installa, nella sua cartella: niente amministratore, e niente che resti agli altri utenti
PrivilegesRequired=lowest
DefaultDirName={autopf}\Gaming Center
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
SetupMutex=GamingCenter.Neferion.installa
RestartApplications=no
DisableWelcomePage=no
DisableProgramGroupPage=yes
DisableReadyPage=yes
UninstallDisplayName=Gaming Center
UninstallDisplayIcon={app}\GamingCenter.exe
SourceDir=..
OutputDir=consegna
OutputBaseFilename=Installa Gaming Center
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
; I colori della finestra vera
WizardStyle=modern dark polar hidebevels
WizardBackColor=#11172f
WizardImageFile=installatore\lato-*.png
WizardSmallImageFile=installatore\segno-*.png
WizardImageBackColor=none
WizardSmallImageBackColor=none
SetupIconFile=src\App\icona.ico

[Languages]
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"

[Messages]
ButtonYes=&Sì
ClickNext=Per cominciare premi "Avanti".
ClickFinish=Per uscire premi "Fine".
WelcomeLabel1=Gaming Center {#Versione}
WelcomeLabel2=I tuoi giochi, i programmi per giocare e gli assistenti IA in una finestra sola.%n%nMi installo solo per te, senza diritti di amministratore. Per togliermi basta passare dalle Impostazioni di Windows, in App installate.%n%nSe mi avevi già, impostazioni e copertine restano come sono.
WizardSelectDir=Dove mi installo
SelectDirDesc=Quella già scritta va bene quasi sempre.
SelectDirLabel3=Mi metto in questa cartella.
SelectDirBrowseLabel=Per sceglierne un'altra premi "Sfoglia".
WizardSelectTasks=Ultima cosa
SelectTasksDesc=Poi comincio.
SelectTasksLabel2=Nel menu Start mi trovi sempre. Se mi vuoi anche altrove, dillo qui.
WizardInstalling=Mi installo
InstallingLabel=Ci metto poco.
FinishedHeadingLabel=Fatto
FinishedLabel=Sono installato, e mi trovi nel menu Start.%n%nI file che avevi scaricato per usarmi non servono più: puoi cancellarli.
ConfirmUninstall=Disinstallare %1?%n%nI giochi, gli screenshot e i programmi che hai installato da lì restano.
UninstalledAll=%1 non c'è più.

[Tasks]
Name: "desktop"; Description: "Metti la mia icona sul desktop"

[Files]
Source: "consegna\programma\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; Fino alla 0.2 era un file solo, che scompattava qui i suoi pezzi: adesso non servono più
Type: filesandordirs; Name: "{%TEMP}\.net\GamingCenter"

[Icons]
; Con questo nome Windows riconosce la finestra nella barra delle applicazioni, e firma le notifiche
Name: "{autoprograms}\Gaming Center"; Filename: "{app}\GamingCenter.exe"; AppUserModelID: "{#Id}"
Name: "{autodesktop}\Gaming Center"; Filename: "{app}\GamingCenter.exe"; AppUserModelID: "{#Id}"; Tasks: desktop

[Registry]
; Il nome per le notifiche lo scrive il programma quando si apre: qui si dice solo di toglierlo insieme a lui
Root: HKCU; Subkey: "Software\Classes\AppUserModelId\{#Id}"; Flags: dontcreatekey uninsdeletekey

[Run]
Filename: "{app}\GamingCenter.exe"; Description: "Apri Gaming Center"; Flags: nowait postinstall skipifsilent

[Code]
// Il programma tiene due segnali di Windows con questi nomi finché è aperto: uno per dire che c'è, l'altro per farsi chiedere il posto
const
  Aperto = 'GamingCenter.Neferion';
  Cambio = 'GamingCenter.Neferion.cambio';

function OpenEvent(Accesso: LongWord; Eredita: Boolean; Nome: String): THandle; external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Segnale: THandle): Boolean; external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Cosa: THandle): Boolean; external 'CloseHandle@kernel32.dll stdcall';

// Senza la pagina di riepilogo l'ultima è questa: il pulsante dica quello che fa
procedure CurPageChanged(Pagina: Integer);
begin
  if Pagina = wpSelectTasks then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
end;

function CeAncora: Boolean;
var
  Segnale: THandle;
begin
  Segnale := OpenEvent($100000, False, Aperto);
  Result := Segnale <> 0;
  if Result then
    CloseHandle(Segnale);
end;

// Chiede il posto a quello aperto, anche se sta in background o se è l'exe scaricato una volta. Se sta installando qualcosa prima lo chiede lui
function SiFaDaParte: Boolean;
var
  Segnale: THandle;
  Giro: Integer;
begin
  Segnale := OpenEvent(2, False, Cambio);
  if Segnale <> 0 then
  begin
    SetEvent(Segnale);
    CloseHandle(Segnale);
  end;
  Giro := 0;
  while CeAncora and (Giro < 60) do
  begin
    Sleep(250);
    Giro := Giro + 1;
  end;
  Result := not CeAncora;
end;

function Libero: Boolean;
begin
  Result := SiFaDaParte;
  while not Result do
  begin
    if SuppressibleMsgBox('Gaming Center è ancora aperto.' + #13#10#13#10 + 'Se sta installando qualcosa aspetta che finisca, poi chiudilo e premi Riprova.', mbError, MB_RETRYCANCEL, IDCANCEL) <> IDRETRY then
      Exit;
    Result := SiFaDaParte;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if Libero then
    Result := ''
  else
    Result := 'Gaming Center è ancora aperto, quindi non posso aggiornarlo. Chiudilo e ricomincia.';
end;

function InitializeUninstall: Boolean;
begin
  Result := Libero;
end;

procedure CurUninstallStepChanged(Passo: TUninstallStep);
var
  Cose: String;
begin
  Cose := ExpandConstant('{localappdata}\GamingCenter');
  if (Passo = usPostUninstall) and DirExists(Cose) then
    if SuppressibleMsgBox('Vuoi cancellare anche le mie impostazioni, le copertine e la chiave di Claude?' + #13#10#13#10 + 'Se pensi di tornare, lasciale: occupano poco.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(Cose, True, True, True);
end;
