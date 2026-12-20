; Built by tools\build-release.ps1, which passes Version, Source and Output.
#ifndef Version
  #error Run tools\build-release.ps1 instead of compiling this file directly.
#endif

; Nmap is downloaded from its own site during setup and never included: its licence does not allow that.
; For a new version change both lines. The hash is in https://nmap.org/dist/sigs/<file>.digest.txt
#define NmapFile "nmap-7.993-setup.exe"
#define NmapHash "22e5928d1738a1b94ffd3643014f52cb87d467dbec4cff9e5f721fe0b3782f1b"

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
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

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
az.DownloadingLabel2=Fayllar yüklənir...
az.ButtonStopDownload=&Dayandır
az.StopDownload=Yükləmə dayandırılsın?
az.ErrorDownloadAborted=Yükləmə dayandırıldı
az.ErrorDownloadFailed=Yüklənmədi: %1 %2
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
tr.DesktopIcon=Masaüstü kısayolu oluştur
ru.DesktopIcon=Создать ярлык на рабочем столе
en.Vendors=Download the vendor database (about 10 MB)
az.Vendors=İstehsalçı bazasını yüklə (təxminən 10 MB)
tr.Vendors=Üretici veritabanını indir (yaklaşık 10 MB)
ru.Vendors=Скачать базу производителей (около 10 МБ)
en.VendorsStatus=Downloading the vendor database...
az.VendorsStatus=İstehsalçı bazası yüklənir...
tr.VendorsStatus=Üretici veritabanı indiriliyor...
ru.VendorsStatus=Загрузка базы производителей...
en.Nmap=Download and install Nmap (about 36 MB, its own window opens)
az.Nmap=Nmap-ı yüklə və quraşdır (təxminən 36 MB, öz pəncərəsi açılır)
tr.Nmap=Nmap indir ve kur (yaklaşık 36 MB, kendi penceresi açılır)
ru.Nmap=Скачать и установить Nmap (около 36 МБ, откроется отдельное окно)
en.NmapStatus=Install Nmap in its own window. TIP continues when it is finished...
az.NmapStatus=Nmap-ı açılan pəncərədə quraşdırın. O bitəndə TIP davam edəcək...
tr.NmapStatus=Nmap'i kendi penceresinde kurun. Tamamlandığında TIP devam eder...
ru.NmapStatus=Установите Nmap в отдельном окне. После завершения TIP продолжит установку...
en.NmapFailed=Nmap could not be downloaded, so it is not installed. TIP works without it; only the Nmap page needs it.
az.NmapFailed=Nmap yüklənmədi, ona görə quraşdırılmayacaq. TIP onsuz işləyir, yalnız Nmap bölməsi ona ehtiyac duyur.
tr.NmapFailed=Nmap indirilemediği için kurulmadı. TIP onsuz da çalışır; yalnızca Nmap sayfası buna ihtiyaç duyar.
ru.NmapFailed=Не удалось скачать Nmap, поэтому он не установлен. TIP работает и без него; он нужен только для страницы Nmap.
en.Launch=Launch TIP
az.Launch=TIP-i aç
tr.Launch=TIP'i başlat
ru.Launch=Запустить TIP
en.StillRunning=TIP is still running. Exit it from the tray icon and try again.
az.StillRunning=TIP hələ işləyir. Tray ikonu ilə ondan çıxın və yenidən cəhd edin.
tr.StillRunning=TIP hâlâ çalışıyor. Sistem tepsisindeki simgeden kapatıp tekrar deneyin.
ru.StillRunning=TIP всё ещё запущен. Закройте его через значок в трее и попробуйте снова.
en.DeleteData=Delete your device list, history and settings too?%n%nChoose No to keep them for a later installation.
az.DeleteData=Cihaz siyahısı, tarixçə və ayarlar da silinsin?%n%nOnları sonrakı quraşdırma üçün saxlamaq istəyirsinizsə, "Xeyr" seçin.
tr.DeleteData=Cihaz listeniz, geçmişiniz ve ayarlarınız da silinsin mi?%n%nSonraki bir kurulum için saklamak isterseniz Hayır'ı seçin.
ru.DeleteData=Удалить также список устройств, историю и настройки?%n%nВыберите «Нет», чтобы сохранить их для следующей установки.

[Tasks]
Name: "vendors"; Description: "{cm:Vendors}"
Name: "nmap"; Description: "{cm:Nmap}"; Check: NmapMissing
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked

[InstallDelete]
; Removes program files of an older version. User data is in another folder.
Type: files; Name: "{app}\*.dll"; Check: IsUpgrade
Type: files; Name: "{app}\*.json"; Check: IsUpgrade

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\TIP"; Filename: "{app}\TIP.exe"
Name: "{autodesktop}\TIP"; Filename: "{app}\TIP.exe"; Tasks: desktopicon

[Run]
; A failed download does not stop the installation. The app has the same button in Settings.
Filename: "{app}\TIP.exe"; Parameters: "--update-vendors ""{app}\data\vendors.txt"""; StatusMsg: "{cm:VendorsStatus}"; Tasks: vendors; Flags: runhidden
; Setup waits here until the window of Nmap is closed. Its licence and Npcap need the answers of the user.
Filename: "{tmp}\{#NmapFile}"; StatusMsg: "{cm:NmapStatus}"; Check: NmapDownloaded
Filename: "{app}\TIP.exe"; Description: "{cm:Launch}"; Flags: postinstall nowait runasoriginaluser skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\data\vendors.txt"
Type: dirifempty; Name: "{app}\data"

[Code]
var
  DownloadPage: TDownloadWizardPage;
  HasNmapSetup: Boolean;

{ The same places as NmapLocator in Tip.Platform.Windows. }
function NmapMissing(): Boolean;
var
  Folder: String;
begin
  Result := not FileExists(ExpandConstant('{commonpf32}\Nmap\nmap.exe')) and not FileExists(ExpandConstant('{commonpf64}\Nmap\nmap.exe'));
  if Result and (RegQueryStringValue(HKLM32, 'SOFTWARE\Nmap', '', Folder) or RegQueryStringValue(HKLM64, 'SOFTWARE\Nmap', '', Folder)) then
    Result := not FileExists(AddBackslash(Folder) + 'nmap.exe');
end;

function NmapDownloaded(): Boolean;
begin
  Result := HasNmapSetup;
end;

procedure InitializeWizard();
begin
  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), 'Nmap', nil);
end;

{ A failed or stopped download does not stop the installation of TIP. Nobody can answer Nmap in a silent one. }
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID <> wpReady) or HasNmapSetup or WizardSilent() or not WizardIsTaskSelected('nmap') then
    Exit;
  DownloadPage.Clear;
  DownloadPage.Add('https://nmap.org/dist/{#NmapFile}', '{#NmapFile}', '{#NmapHash}');
  DownloadPage.Show;
  try
    try
      DownloadPage.Download;
      HasNmapSetup := True;
    except
      Log(GetExceptionMessage);
      if not DownloadPage.AbortedByUser then
        SuppressibleMsgBox(CustomMessage('NmapFailed'), mbInformation, MB_OK, IDOK);
    end;
  finally
    DownloadPage.Hide;
  end;
end;

{ An existing folder of another program must not lose its files. }
function IsUpgrade(): Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\TIP.exe'));
end;

{ False when TIP is still running after 10 seconds. }
function CloseTip(): Boolean;
var
  Code: Integer;
begin
  Result := True;
  if IsUpgrade() then
    if Exec(ExpandConstant('{app}\TIP.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code) then
      Result := Code = 0;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not CloseTip() then
    Result := CustomMessage('StillRunning');
end;

function InitializeUninstall(): Boolean;
begin
  Result := CloseTip();
  if not Result then
    SuppressibleMsgBox(CustomMessage('StillRunning'), mbError, MB_OK, IDOK);
end;

{ The app writes "start with Windows" for its own user, who may not be the administrator that uninstalls.
  Entries of another copy, such as the portable version, are kept. }
procedure RemoveAutostart();
var
  Users: TArrayOfString;
  I: Integer;
  Key, Value: String;
begin
  if RegGetSubkeyNames(HKEY_USERS, '', Users) then
    for I := 0 to GetArrayLength(Users) - 1 do
    begin
      Key := Users[I] + '\Software\Microsoft\Windows\CurrentVersion\Run';
      if RegQueryStringValue(HKEY_USERS, Key, 'TIP', Value) and
         (Pos(Lowercase(ExpandConstant('{app}\TIP.exe')), Lowercase(Value)) > 0) then
        RegDeleteValue(HKEY_USERS, Key, 'TIP');
    end;
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step <> usPostUninstall then
    Exit;
  RemoveAutostart();
  if DirExists(ExpandConstant('{localappdata}\TIP')) then
    if SuppressibleMsgBox(CustomMessage('DeleteData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(ExpandConstant('{localappdata}\TIP'), True, True, True);
end;
