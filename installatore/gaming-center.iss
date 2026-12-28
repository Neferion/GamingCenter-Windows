; Il programma di installazione di Gaming Center, per Inno Setup 6.7, in inglese e in italiano.
; Si costruisce su Windows, dopo aver pubblicato il programma in una cartella:
;   dotnet publish src/App -c Release -o consegna/programma
;   ISCC /DVersione=1.0 installatore\gaming-center.iss

#ifndef Versione
  #error Manca la versione: ISCC /DVersione=1.0
#endif
#define Id "Neferion.GamingCenter"
#define Casa "https://github.com/Neferion/GamingCenter-Windows"

[Setup]
AppId={{8B8ED0E1-A829-4798-BE78-AAC7CCA60605}
AppName=Gaming Center
AppVersion={#Versione}
AppVerName=Gaming Center {#Versione}
AppPublisher=Neferion & Claude AI
AppPublisherURL={#Casa}
AppSupportURL={#Casa}/issues
AppUpdatesURL={#Casa}/releases/latest
AppCopyright=Neferion & Claude AI
AppComments={cm:Commento}
VersionInfoVersion={#Versione}
VersionInfoDescription=Gaming Center Setup
; La lingua è quella di Windows. Chi ne ha una terza sceglie fra le due
ShowLanguageDialog=auto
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
OutputBaseFilename=GamingCenter-Setup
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
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"

[Messages]
WelcomeLabel1=Gaming Center {#Versione}

en.ClickNext=Click "Next" to begin.
en.ClickFinish=Click "Finish" to exit.
en.WelcomeLabel2=Your games, the programs you need to play and AI assistants, all in one window.%n%nI install just for you, without administrator rights. To remove me, go to Windows Settings, under Installed apps.%n%nIf you already had me, your settings and covers stay as they are.%n%nMade by Neferion & Claude AI.
en.WizardSelectDir=Where to install
en.SelectDirDesc=The one already there is almost always fine.
en.SelectDirLabel3=I'll go in this folder.
en.SelectDirBrowseLabel=To choose another one, click "Browse".
en.WizardSelectTasks=One last thing
en.SelectTasksDesc=Then I'll start.
en.SelectTasksLabel2=You'll always find me in the Start menu. If you want me somewhere else too, say so here.
en.WizardInstalling=Installing
en.InstallingLabel=This won't take long.
en.FinishedHeadingLabel=Done
en.FinishedLabel=I'm installed, and you'll find me in the Start menu.%n%nYou don't need the file you downloaded anymore: you can delete it.
en.ConfirmUninstall=Uninstall %1?%n%nYour games, your screenshots and the programs you installed from there stay.
en.UninstalledAll=%1 is no longer on this PC.

it.ButtonYes=&Sì
it.ClickNext=Per cominciare premi "Avanti".
it.ClickFinish=Per uscire premi "Fine".
it.WelcomeLabel2=I tuoi giochi, i programmi per giocare e gli assistenti IA in una finestra sola.%n%nMi installo solo per te, senza diritti di amministratore. Per disinstallarmi basta passare dalle Impostazioni di Windows, in App installate.%n%nSe mi avevi già, impostazioni e copertine restano come sono.%n%nFatto da Neferion & Claude AI.
it.WizardSelectDir=Dove mi installo
it.SelectDirDesc=Quella già scritta va bene quasi sempre.
it.SelectDirLabel3=Mi metto in questa cartella.
it.SelectDirBrowseLabel=Per sceglierne un'altra premi "Sfoglia".
it.WizardSelectTasks=Un'ultima cosa
it.SelectTasksDesc=Poi comincio.
it.SelectTasksLabel2=Nel menu Start mi trovi sempre. Se mi vuoi anche altrove, dillo qui.
it.WizardInstalling=Installazione in corso
it.InstallingLabel=Ci metto poco.
it.FinishedHeadingLabel=Fatto
it.FinishedLabel=Sono installato, e mi trovi nel menu Start.%n%nIl file che hai scaricato non serve più: puoi cancellarlo.
it.ConfirmUninstall=Disinstallare %1?%n%nI giochi, gli screenshot e i programmi che hai installato da lì restano.
it.UninstalledAll=%1 non è più su questo PC.

[CustomMessages]
en.Commento=Your games, the programs you need to play and AI assistants, all in one window.
it.Commento=I tuoi giochi, i programmi per giocare e gli assistenti IA in una finestra sola.
en.Desktop=Put my icon on the desktop
it.Desktop=Metti la mia icona sul desktop
en.Apri=Open Gaming Center
it.Apri=Apri Gaming Center
en.AncoraAperto=Gaming Center is still open.%n%nIf it's installing something, wait for it to finish, then close it and click Retry.
it.AncoraAperto=Gaming Center è ancora aperto.%n%nSe sta installando qualcosa aspetta che finisca, poi chiudilo e premi Riprova.
en.NonPosso=Gaming Center is still open, so I can't update it. Close it and start again.
it.NonPosso=Gaming Center è ancora aperto, quindi non posso aggiornarlo. Chiudilo e ricomincia.
en.AncheIlResto=Delete my settings, the covers and the Claude key too?%n%nIf you think you'll be back, leave them: they take up little space.
it.AncheIlResto=Vuoi cancellare anche le mie impostazioni, le copertine e la chiave di Claude?%n%nSe pensi di tornare, lasciale: occupano poco.

[Tasks]
Name: "desktop"; Description: "{cm:Desktop}"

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
Filename: "{app}\GamingCenter.exe"; Description: "{cm:Apri}"; Flags: nowait postinstall skipifsilent

[Code]
// Il programma tiene due segnali di Windows con questi nomi finché è aperto: uno per dire che c'è, l'altro per farsi chiedere il posto
const
  Aperto = 'GamingCenter.Neferion';
  Cambio = 'GamingCenter.Neferion.cambio';

function OpenEvent(Accesso: LongWord; Eredita: Boolean; Nome: String): THandle; external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Segnale: THandle): Boolean; external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Cosa: THandle): Boolean; external 'CloseHandle@kernel32.dll stdcall';

function Frase(Nome: String): String;
begin
  Result := CustomMessage(Nome);
  StringChangeEx(Result, '%n', #13#10, True);
end;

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
    if SuppressibleMsgBox(Frase('AncoraAperto'), mbError, MB_RETRYCANCEL, IDCANCEL) <> IDRETRY then
      Exit;
    Result := SiFaDaParte;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if Libero then
    Result := ''
  else
    Result := Frase('NonPosso');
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
    if SuppressibleMsgBox(Frase('AncheIlResto'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(Cose, True, True, True);
end;
