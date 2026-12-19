; Built by tools\build-release.ps1, which passes Version, Source and Output.
#ifndef Version
  #error Run tools\build-release.ps1 instead of compiling this file directly.
#endif

[Setup]
AppId={{6E0B5C1D-3C1B-4B5E-9B57-7D0F6C5A41E2}
AppName=TIP
AppVersion={#Version}
AppVerName=TIP {#Version}
AppPublisher=TIP contributors
VersionInfoVersion={#Version}
DefaultDirName={autopf}\TIP
DisableProgramGroupPage=yes
DisableDirPage=no
DisableWelcomePage=no
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#Output}
OutputBaseFilename=TIP-Setup-{#Version}
SetupIconFile=..\src\Tip.App\Assets\tip.ico
UninstallDisplayIcon={app}\TIP.exe
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes
UsePreviousLanguage=no
CloseApplications=no

[Languages]
Name: "az"; MessagesFile: "compiler:Default.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[LangOptions]
az.LanguageName=Azərbaycan
az.LanguageID=$042C

[Messages]
az.SetupAppTitle=Quraşdırma
az.SetupWindowTitle=Quraşdırma - %1
az.UninstallAppTitle=Silinmə
az.UninstallAppFullTitle=%1 proqramının silinməsi
az.ConfirmTitle=Təsdiq
az.ErrorTitle=Xəta
az.InformationTitle=Məlumat
az.ExitSetupTitle=Quraşdırmadan çıxış
az.ExitSetupMessage=Quraşdırma bitməyib. İndi çıxsanız, proqram quraşdırılmayacaq.%n%nÇıxılsın?
az.ButtonBack=< &Geri
az.ButtonNext=&Növbəti >
az.ButtonInstall=&Quraşdır
az.ButtonCancel=Ləğv et
az.ButtonYes=&Bəli
az.ButtonNo=&Xeyr
az.ButtonFinish=&Bitir
az.ButtonBrowse=&Seç...
az.ButtonWizardBrowse=S&eç...
az.ButtonNewFolder=&Yeni qovluq
az.ClickNext=Davam etmək üçün "Növbəti", çıxmaq üçün "Ləğv et" düyməsini basın.
az.BrowseDialogTitle=Qovluq seçin
az.BrowseDialogLabel=Siyahıdan qovluq seçin və OK basın.
az.WelcomeLabel1=[name] quraşdırılır
az.WelcomeLabel2=Kompüterinizə [name/ver] quraşdırılacaq.
az.WizardLicense=Lisenziya
az.LicenseLabel=Davam etməzdən əvvəl lisenziyanı oxuyun.
az.LicenseLabel3=Quraşdırmaq üçün lisenziya ilə razılaşmalısınız.
az.LicenseAccepted=&Razıyam
az.LicenseNotAccepted=Razı &deyiləm
az.WizardSelectDir=Qovluq seçimi
az.SelectDirDesc=[name] hara quraşdırılsın?
az.SelectDirLabel3=[name] bu qovluğa quraşdırılacaq.
az.SelectDirBrowseLabel=Başqa qovluq üçün "Seç" düyməsini basın.
az.DiskSpaceMBLabel=Ən azı [mb] MB boş yer lazımdır.
az.DiskSpaceGBLabel=Ən azı [gb] GB boş yer lazımdır.
az.DirExistsTitle=Qovluq var
az.DirExists=Bu qovluq artıq var:%n%n%1%n%nOra quraşdırılsın?
az.WizardSelectTasks=Əlavə seçimlər
az.SelectTasksDesc=Daha nə edilsin?
az.SelectTasksLabel2=İstədiklərinizi seçin və "Növbəti" basın.
az.WizardReady=Quraşdırmağa hazırdır
az.ReadyLabel1=[name] quraşdırılmağa hazırdır.
az.ReadyLabel2a=Başlamaq üçün "Quraşdır", dəyişmək üçün "Geri" düyməsini basın.
az.ReadyLabel2b=Başlamaq üçün "Quraşdır" düyməsini basın.
az.ReadyMemoDir=Qovluq:
az.ReadyMemoTasks=Əlavə seçimlər:
az.WizardPreparing=Hazırlanır
az.PreparingDesc=[name] quraşdırılmağa hazırlanır.
az.WizardInstalling=Quraşdırılır
az.InstallingLabel=[name] quraşdırılır, gözləyin.
az.FinishedHeadingLabel=[name] quraşdırıldı
az.FinishedLabelNoIcons=[name] kompüterinizə quraşdırıldı.
az.FinishedLabel=[name] kompüterinizə quraşdırıldı. Onu Start menyusundan aça bilərsiniz.
az.ClickFinish=Çıxmaq üçün "Bitir" düyməsini basın.
az.StatusExtractFiles=Fayllar yazılır...
az.StatusCreateIcons=Qısayollar yaradılır...
az.StatusSavingUninstall=Silinmə məlumatı yazılır...
az.StatusRunProgram=Quraşdırma tamamlanır...
az.StatusRollback=Dəyişikliklər geri qaytarılır...
az.SetupAborted=Quraşdırma bitmədi.%n%nProblemi həll edib yenidən başladın.
az.ConfirmUninstall=%1 silinsin?
az.UninstallStatusLabel=%1 silinir, gözləyin.
az.UninstalledAll=%1 silindi.
az.UninstalledMost=%1 silindi.%n%nBəzi fayllar qaldı, onları əl ilə silə bilərsiniz.
az.StatusUninstalling=%1 silinir...

[CustomMessages]
en.DesktopIcon=Create a desktop shortcut
az.DesktopIcon=Masaüstündə qısayol yarat
en.Vendors=Download the vendor database from IEEE (about 6 MB)
az.Vendors=İstehsalçı bazasını IEEE-dən yüklə (təxminən 6 MB)
en.VendorsStatus=Downloading the vendor database...
az.VendorsStatus=İstehsalçı bazası yüklənir...
en.Launch=Launch TIP
az.Launch=TIP-i aç
en.DeleteData=Delete your device list, history and settings too?%n%nChoose No to keep them for a later installation.
az.DeleteData=Cihaz siyahısı, tarixçə və ayarlar da silinsin?%n%nOnları sonrakı quraşdırma üçün saxlamaq istəyirsinizsə, "Xeyr" seçin.

[Tasks]
Name: "vendors"; Description: "{cm:Vendors}"
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked

[InstallDelete]
; Removes program files of an older version. User data is in another folder.
Type: files; Name: "{app}\*.dll"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\TIP"; Filename: "{app}\TIP.exe"
Name: "{autodesktop}\TIP"; Filename: "{app}\TIP.exe"; Tasks: desktopicon

[Registry]
; Only removes the "start with Windows" entry that the app may have made.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "TIP"; Flags: dontcreatekey uninsdeletevalue

[Run]
; A failed download does not stop the installation. The app has the same button in Settings.
Filename: "{app}\TIP.exe"; Parameters: "--update-vendors ""{app}\data\vendors.txt"""; StatusMsg: "{cm:VendorsStatus}"; Tasks: vendors; Flags: runhidden
Filename: "{app}\TIP.exe"; Description: "{cm:Launch}"; Flags: postinstall nowait runasoriginaluser skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\data\vendors.txt"
Type: dirifempty; Name: "{app}\data"

[Code]
procedure CloseTip();
var
  Code: Integer;
begin
  if FileExists(ExpandConstant('{app}\TIP.exe')) then
    Exec(ExpandConstant('{app}\TIP.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseTip();
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  CloseTip();
  Result := True;
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if (Step = usPostUninstall) and DirExists(ExpandConstant('{localappdata}\TIP')) then
    if SuppressibleMsgBox(CustomMessage('DeleteData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(ExpandConstant('{localappdata}\TIP'), True, True, True);
end;
