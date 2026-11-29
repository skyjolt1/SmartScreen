using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Text.Json;
using System.Globalization;
using System.Security.Principal;
using System.Diagnostics;
using W=System.Windows;
using C=System.Windows.Controls;
using Forms=System.Windows.Forms;
namespace SmartScreen;
internal sealed partial class MainWindow:Window
{
    private static readonly Brush BackgroundBrush=new SolidColorBrush(Color.FromRgb(235,241,245));
    private static readonly Brush PanelBrush=new SolidColorBrush(Color.FromRgb(248,250,252));
    private static readonly Brush TextBrush=new SolidColorBrush(Color.FromRgb(35,56,75));
    private static readonly Brush Muted=new SolidColorBrush(Color.FromRgb(86,106,124));
    private readonly C.CheckBox fpsSmooth=new(){Content="Дополнительное сглаживание FPS (EMA)",Foreground=TextBrush,Margin=new Thickness(0,8,0,4)};
    private readonly ComboBox fpsWindows=new(){Width=110,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,8)};
    private readonly ComboBox fpsRates=new(){Width=110,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,8)};
    private readonly ComboBox targets=new(){MinWidth=185,Margin=new Thickness(0,0,0,8),DisplayMemberPath="Label"}; private readonly C.CheckBox overrideColors=new(){Content="Использовать общие пороги",Foreground=TextBrush}; private readonly C.TextBox[] thresholds=Enumerable.Range(0,7).Select(_=>new C.TextBox{Width=72,Margin=new Thickness(0,2,8,2)}).ToArray();
    private readonly ComboBox desktopSkins=new(){MinWidth=185,Margin=new Thickness(0,0,0,8)};private readonly ComboBox modes=new(){MinWidth=185,Margin=new Thickness(0,0,0,8),DisplayMemberPath="Label"};private readonly TextBlock modeStatus=new(){Foreground=Muted,Margin=new Thickness(0,0,0,8)};
    private readonly ComboBox skins=new(){MinWidth=185,Margin=new Thickness(0,0,10,0)};
    private readonly C.CheckBox send=new(){Content="Передавать на USB",IsChecked=true,Foreground=TextBrush,VerticalAlignment=VerticalAlignment.Center};
    private readonly C.CheckBox autoStart=new(){Content="Запускать вместе с Windows (с правами администратора)",Foreground=TextBrush,Margin=new Thickness(0,12,0,0)};
    private readonly C.CheckBox trayOption=new(){Content="Сворачивать в трей",Foreground=TextBrush,IsChecked=true,Margin=new Thickness(0,12,0,0)};
    private readonly C.CheckBox preserveAspect=new(){Content="Сохранять пропорции скина",Foreground=TextBrush,Margin=new Thickness(0,0,0,8)};private readonly ComboBox rotationChoice=new(){ItemsSource=new[]{0,90,180,270},Width=100,Margin=new Thickness(0,0,0,8)};private readonly C.Image preview=new(){Stretch=Stretch.Uniform,MaxWidth=480,MaxHeight=480};
    private readonly TextBlock status=new(){Foreground=Muted,TextWrapping=TextWrapping.Wrap};
    private readonly TextBlock diagnostics=new(){Foreground=TextBrush,TextWrapping=TextWrapping.Wrap,FontFamily=new FontFamily("Consolas")};
    private readonly TextBlock errors=new(){Foreground=Brushes.Firebrick,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};
    private readonly TextBlock summary=new(){Foreground=TextBrush,FontSize=17,TextWrapping=TextWrapping.Wrap};
    private readonly TextBlock selectedInfo=new(){Foreground=Muted,TextWrapping=TextWrapping.Wrap};
    private readonly C.TextBox search=new(){Margin=new Thickness(0,0,0,8)};
    private readonly DataGrid sensorGrid=new(){IsReadOnly=true,AutoGenerateColumns=true,CanUserAddRows=false,HeadersVisibility=DataGridHeadersVisibility.Column,Background=new SolidColorBrush(Color.FromRgb(245,248,251)),RowBackground=Brushes.White,AlternatingRowBackground=new SolidColorBrush(Color.FromRgb(235,241,247)),AlternationCount=2,Foreground=Brushes.Black,GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,RowHeight=30,EnableRowVirtualization=true};
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(200)};
    private readonly string root=Path.Combine(AppContext.BaseDirectory,"Skins");
    private readonly bool elevated=new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    private GuiSettings settings=GuiSettingsStore.Load();
    private MonitorSession? session;
    private Forms.NotifyIcon? tray;
    private bool switching,closing,ready,pendingClose,loadingSkins,locked,resumePending;private readonly C.CheckBox offLocked=new(){Content="Выключать экран при блокировке Windows",Foreground=TextBrush};private readonly ComboBox brightnessChoice=new(){Width=160,DisplayMemberPath="Label"};private sealed record BrightnessRow(int Value,string Label);
    private readonly bool smokeMode;
    private long previousRender=-1;
    private long previousGridUpdate;
    private long previousBytes,previousTime;
    private double transferRate;
    private ushort[]? previousPixels; private WriteableBitmap? previewBitmap; private TabControl? tabControl;
    public MainWindow(bool smoke=false,bool startMinimized=false,int? smokeRotation=null){if(smoke&&smokeRotation.HasValue)settings=settings with{Rotation=ScreenRotation.Normalize(smokeRotation.Value)};
        smokeMode=smoke; Title="SmartScreen 0.0.23 • Мониторинг ПК";Width=1180;Height=810;MinWidth=880;MinHeight=620;FontFamily=new FontFamily("Segoe UI");FontSize=14;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=BackgroundBrush;Foreground=TextBrush;
        var layout=new DockPanel{Margin=new Thickness(18)};
        var header=new StackPanel{Margin=new Thickness(0,0,0,14)};
        header.Children.Add(new TextBlock{Text="SmartScreen",FontSize=28,FontWeight=FontWeights.Bold,Foreground=TextBrush});
        header.Children.Add(new TextBlock{Text="Turing 3.5″ IPS V2  •  Revision A  •  0.0.23",Foreground=Muted});
        DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
        status.Margin=new Thickness(0,12,0,0);DockPanel.SetDock(status,Dock.Bottom);layout.Children.Add(status);
        var tabs=new TabControl{Background=PanelBrush,BorderBrush=new SolidColorBrush(Color.FromRgb(200,214,225)),Padding=new Thickness(4)}; tabControl=tabs;
        tabs.Items.Add(Tab("Дисплей",DisplayPage()));
        tabs.Items.Add(Tab("Датчики",SensorPage()));
        tabs.Items.Add(Tab("Настройки",SettingsPage()));
        tabs.Items.Add(Tab("Диагностика",DiagnosticsPage()));tabs.Items.Add(Tab("Галерея",GalleryPage()));tabs.SelectionChanged+=async(_,e)=>{if(!ReferenceEquals(e.Source,tabs))return;if(tabs.SelectedIndex==4&&gallery.Children.Count==0)await RefreshGallery();if(tabs.SelectedIndex==1){RefreshSourceChoices();UpdateSensors(true);}};
        layout.Children.Add(tabs);Content=layout;
        fpsSmooth.IsChecked=settings.FpsSmoothing;fpsSmooth.Checked+=(_,_)=>ChangeSettings();fpsSmooth.Unchecked+=(_,_)=>ChangeSettings();fpsWindows.ItemsSource=RefreshModes.Windows;fpsWindows.SelectedItem=RefreshModes.NormalizeWindow(settings.FpsWindowMs);fpsWindows.SelectionChanged+=(_,_)=>ChangeSettings();fpsRates.ItemsSource=RefreshModes.Rates;fpsRates.SelectedItem=RefreshModes.Normalize(settings.FpsRefreshHz);fpsRates.SelectionChanged+=(_,_)=>ChangeSettings();send.IsChecked=settings.SendToDisplay&&!smoke;trayOption.IsChecked=settings.MinimizeToTray;
        modes.ItemsSource=new ModeRow[]{new(ScreenMode.Auto,"Автоматически"),new(ScreenMode.Game,"Игра"),new(ScreenMode.Desktop,"Рабочий стол")};modes.SelectedItem=((ModeRow[])modes.ItemsSource).FirstOrDefault(x=>x.Mode==settings.Mode)??((ModeRow[])modes.ItemsSource)[0];modes.SelectionChanged+=(_,_)=>ChangeSettings();rotationChoice.SelectedItem=ScreenRotation.Normalize(settings.Rotation);rotationChoice.SelectionChanged+=async(_,_)=>{if(!ready||switching||closing)return;settings=settings with{Rotation=(int)rotationChoice.SelectedItem};gallery.Children.Clear();await SwitchSkin();};preserveAspect.IsChecked=settings.PreserveSkinAspect;preserveAspect.Checked+=async(_,_)=>await ChangeAspect();preserveAspect.Unchecked+=async(_,_)=>await ChangeAspect();LoadSkins(); LoadTargets(); LoadThresholds();InitSources();brightnessChoice.ItemsSource=new[]{new BrightnessRow(-1,"Не изменять")}.Concat(Enumerable.Range(1,10).Select(i=>new BrightnessRow(i*5,i*5+"%"))).ToArray();brightnessChoice.SelectedItem=((BrightnessRow[])brightnessChoice.ItemsSource).FirstOrDefault(x=>x.Value==settings.Brightness)??((BrightnessRow[])brightnessChoice.ItemsSource)[0];offLocked.IsChecked=settings.OffWhenLocked;brightnessChoice.SelectionChanged+=(_,_)=>ChangeSettings();offLocked.Checked+=(_,_)=>ChangeSettings();offLocked.Unchecked+=(_,_)=>ChangeSettings(); targets.SelectionChanged+=(_,_)=>{if(session!=null)session.ManualPid=(targets.SelectedItem as TargetRow)?.Pid??0;};
        skins.SelectionChanged+=async(_,_)=>{if(ready&&!loadingSkins)await SwitchSkin();};desktopSkins.SelectionChanged+=async(_,_)=>{if(ready&&!loadingSkins)await SwitchSkin();};
        send.Checked+=(_,_)=>ChangeSettings();send.Unchecked+=(_,_)=>ChangeSettings();
        trayOption.Checked+=(_,_)=>ChangeSettings();trayOption.Unchecked+=(_,_)=>ChangeSettings();
        search.TextChanged+=(_,_)=>UpdateSensors(true);
        timer.Tick+=(_,_)=>Tick();
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized&&trayOption.IsChecked==true&&tray!=null)Hide();};
        Closing+=async(_,e)=>{
            if(closing)return; if(switching){e.Cancel=true;pendingClose=true;return;}
            e.Cancel=true;closing=true;Microsoft.Win32.SystemEvents.SessionSwitch-=OnSessionSwitch;Microsoft.Win32.SystemEvents.PowerModeChanged-=OnPowerMode;timer.Stop();IsEnabled=false;
            try{if(session!=null)await session.DisposeAsync();}finally{tray?.Dispose();Close();}
        };
        Loaded+=async(_,_)=>{
            if(!smoke){SetupTray();try{autoStart.IsChecked=Autostart.Enabled();}catch(Exception ex){autoStart.IsEnabled=false;autoStart.ToolTip=ex.Message;} if(!elevated)autoStart.IsEnabled=false; autoStart.Click+=(_,_)=>{try{Autostart.Set(autoStart.IsChecked==true);status.Text="Настройка автозапуска сохранена";}catch(Exception ex){status.Text=ex.Message;try{autoStart.IsChecked=Autostart.Enabled();}catch{}}};}else autoStart.IsEnabled=false;
            if(!smoke){Microsoft.Win32.SystemEvents.SessionSwitch+=OnSessionSwitch;Microsoft.Win32.SystemEvents.PowerModeChanged+=OnPowerMode;}ready=true;await SwitchSkin();timer.Start();if(startMinimized&&!smoke){WindowState=WindowState.Minimized;}
            if(smoke){for(int i=0;i<30 && (session?.Snapshot.Pixels==null||session.Snapshot.Values.Count==0);i++)await Task.Delay(200); var snap=session?.Snapshot;if(snap?.Pixels?.Length==153600 && snap.Values.Count>0 && preview.Source!=null && snap.Width==(ScreenRotation.Landscape(settings.Rotation)?480:320)){await RefreshGallery();if(gallery.Children.Count<1){Console.Error.WriteLine("GUI gallery count: "+gallery.Children.Count);Environment.ExitCode=1;}else Console.WriteLine($"GUI SMOKE PASS: {snap.Values.Count} sensors, {snap.RenderCount} rendered frames, {gallery.Children.Count} gallery previews, {snap.Width}x{snap.Height}, no USB.");}else{Console.Error.WriteLine("GUI SMOKE FAIL: "+snap?.SensorError);Environment.ExitCode=1;}Close();}
        };
    }
    private static TabItem Tab(string label,W.UIElement content)=>new(){Header=label,Content=content,Padding=new Thickness(18,9,18,9),FontSize=14};
    private static StackPanel Stack()=>new(){Margin=new Thickness(18)};
    private static TextBlock Label(string value)=>new(){Text=value,FontSize=17,FontWeight=FontWeights.SemiBold,Foreground=TextBrush,Margin=new Thickness(0,0,0,8)};
    private W.UIElement DisplayPage(){
        var grid=new Grid{Margin=new Thickness(18)};
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var left=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        left.Children.Add(new Border{Background=Brushes.Black,BorderBrush=Muted,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(6),Child=preview});
        left.Children.Add(new TextBlock{Text="Живой предпросмотр • RGB565",Foreground=Muted,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,8,0,0)});
        grid.Children.Add(left);
        var right=new StackPanel{Margin=new Thickness(16,12,0,0)};
        right.Children.Add(Label("Дисплей"));right.Children.Add(new TextBlock{Text="Ориентация экрана, °",Foreground=Muted,Margin=new Thickness(0,0,0,4)});right.Children.Add(rotationChoice);right.Children.Add(preserveAspect);right.Children.Add(new TextBlock{Text="Режим работы",Foreground=Muted,Margin=new Thickness(0,0,0,4)});right.Children.Add(modes);right.Children.Add(modeStatus);right.Children.Add(Label("Игровой скин"));right.Children.Add(skins);right.Children.Add(Label("Скин рабочего стола"));right.Children.Add(desktopSkins);right.Children.Add(selectedInfo);
        var refresh=new C.Button{Content="Обновить список скинов",Margin=new Thickness(0,12,0,8),Padding=new Thickness(8)};
        refresh.Click+=(_,_)=>LoadSkins();right.Children.Add(refresh);
        var folder=new C.Button{Content="Открыть папку скинов",Padding=new Thickness(8),Margin=new Thickness(0,0,0,12)};
        folder.Click+=(_,_)=>{try{Directory.CreateDirectory(SkinPackages.UserRoot);Process.Start(new ProcessStartInfo(SkinPackages.UserRoot){UseShellExecute=true});}catch(Exception ex){status.Text=ex.Message;}};
        right.Children.Add(folder);var import=new C.Button{Content="Импорт ZIP",Padding=new Thickness(6),Margin=new Thickness(0,0,0,5)};import.Click+=async(_,_)=>await ImportSkin();right.Children.Add(import);var export=new C.Button{Content="Экспорт ZIP",Padding=new Thickness(6),Margin=new Thickness(0,0,0,8)};export.Click+=async(_,_)=>await ExportSkin();right.Children.Add(export);right.Children.Add(send);right.Children.Add(Label("Источник FPS"));right.Children.Add(targets);var refreshTargets=new C.Button{Content="Обновить список процессов",Padding=new Thickness(5)};refreshTargets.Click+=(_,_)=>LoadTargets();right.Children.Add(refreshTargets);var remember=new C.Button{Content="Запомнить выбранный процесс как игру",Padding=new Thickness(5),Margin=new Thickness(0,5,0,0)};remember.Click+=(_,_)=>RememberGame();right.Children.Add(remember);var forget=new C.Button{Content="Очистить список запомненных игр",Padding=new Thickness(5),Margin=new Thickness(0,5,0,0)};forget.Click+=(_,_)=>{if(W.MessageBox.Show("Очистить только пользовательский список игр?","SmartScreen",MessageBoxButton.YesNo)==MessageBoxResult.Yes){settings=settings with{RememberedGames=[]};session?.SetRemembered([]);SaveSettings();status.Text="Список очищен";}};right.Children.Add(forget);
        right.Children.Add(new Separator{Margin=new Thickness(0,18,0,14)});
        right.Children.Add(Label("Текущие показатели"));right.Children.Add(summary);
        Grid.SetColumn(right,1);grid.Children.Add(new ScrollViewer{Content=right,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});Grid.SetColumn(grid.Children[grid.Children.Count-1],1);return grid;
    }
    private W.UIElement SensorPage(){
        var panel=new DockPanel{Margin=new Thickness(18)};
        var head=new StackPanel();head.Children.Add(SourceControls());head.Children.Add(Label("Каталог датчиков"));head.Children.Add(new TextBlock{Text="Поиск по названию или идентификатору",Foreground=Muted});head.Children.Add(search);var filters=new StackPanel{Orientation=Orientation.Horizontal};filters.Children.Add(sensorGroup);filters.Children.Add(rawSensors);var copy=new C.Button{Content="Копировать ID",Margin=new Thickness(12,0,0,0),Padding=new Thickness(8,3,8,3)};copy.Click+=(_,_)=>{if(sensorGrid.SelectedItem is SensorRow r)try{W.Clipboard.SetText(r.Идентификатор);}catch(Exception ex){status.Text=ex.Message;}};filters.Children.Add(copy);head.Children.Add(filters);head.Children.Add(sensorCount);
        DockPanel.SetDock(head,Dock.Top);panel.Children.Add(head);panel.Children.Add(sensorGrid);return panel;
    }
    private W.UIElement SettingsPage(){
        var panel=Stack();panel.Children.Add(Label("Работа приложения"));panel.Children.Add(Label("Яркость Revision A"));panel.Children.Add(brightnessChoice);panel.Children.Add(offLocked);panel.Children.Add(trayOption);panel.Children.Add(autoStart);panel.Children.Add(new TextBlock{Text="Автозапуск использует Планировщик заданий Windows для текущей учетной записи. Отключается здесь же.",Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
        panel.Children.Add(new TextBlock{Text=elevated?"Программа запущена с правами администратора.":"Для CPU-температуры и захвата кадров может потребоваться запуск от администратора.",Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,16,0,8)});
        panel.Children.Add(new TextBlock{Text="Настройки сохраняются локально. Редактор скинов, профили игр и запись истории не включены.",Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)});
        panel.Children.Add(new Separator{Margin=new Thickness(0,16,0,12)}); panel.Children.Add(Label("Частота обновления FPS, Гц"));panel.Children.Add(fpsRates);panel.Children.Add(new TextBlock{Text="5–50 Гц: частота изменения цифр FPS. Рекомендуется 10 Гц; более высокие частоты экспериментальные.",Foreground=Muted,TextWrapping=TextWrapping.Wrap});
        panel.Children.Add(Label("Окно усреднения FPS, мс"));panel.Children.Add(fpsWindows);panel.Children.Add(new TextBlock{Text="50–1000 мс, шаг 50 мс. График frametime не сглаживается.",Foreground=Muted,TextWrapping=TextWrapping.Wrap});
        panel.Children.Add(fpsSmooth);panel.Children.Add(new TextBlock{Text="EMA: сглаживает только число FPS, постоянная времени 150 мс. Добавляет задержку реакции; выключается независимо от окна.",Foreground=Muted,TextWrapping=TextWrapping.Wrap});
        panel.Children.Add(new Separator{Margin=new Thickness(0,16,0,12)});panel.Children.Add(Label("Цветовые предупреждения"));panel.Children.Add(overrideColors);
        string[] labels=["FPS: красный ниже","FPS: оранжевый ниже","FPS: зелёный от","CPU: предупреждение °C","CPU: критический °C","GPU: предупреждение °C","GPU: критический °C"];
        for(int i=0;i<labels.Length;i++){var line=new StackPanel{Orientation=Orientation.Horizontal};line.Children.Add(thresholds[i]);line.Children.Add(new TextBlock{Text=labels[i],Foreground=TextBrush,VerticalAlignment=VerticalAlignment.Center});panel.Children.Add(line);}
        var apply=new C.Button{Content="Применить пороги",Padding=new Thickness(6),Margin=new Thickness(0,8,0,0)};apply.Click+=async(_,_)=>await ApplyThresholds();panel.Children.Add(apply);
        return new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
    private W.UIElement DiagnosticsPage(){
        var panel=Stack();panel.Children.Add(Label("Состояние системы"));panel.Children.Add(HealthCards());var copy=new C.Button{Content="Копировать диагностику",Padding=new Thickness(8),Margin=new Thickness(0,0,0,12)};copy.Click+=(_,_)=>{try{W.Clipboard.SetText(diagnostics.Text+"\n"+errors.Text);}catch(Exception ex){status.Text=ex.Message;}};panel.Children.Add(copy);panel.Children.Add(Label("Подробности"));panel.Children.Add(diagnostics);panel.Children.Add(errors);
        var scroll=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};return scroll;
    }
    private sealed record ModeRow(ScreenMode Mode,string Label);
    private sealed record TargetRow(int Pid,string Label);
    private void RememberGame(){if(targets.SelectedItem is not TargetRow t||t.Pid<=0){status.Text="Выберите процесс игры";return;}try{using var p=Process.GetProcessById(t.Pid);string path=p.MainModule?.FileName??throw new IOException("Путь к процессу недоступен");var list=new HashSet<string>(settings.RememberedGames??[],StringComparer.OrdinalIgnoreCase);list.Add(path);settings=settings with{RememberedGames=list.ToArray()};session?.SetRemembered(settings.RememberedGames);SaveSettings();status.Text="Игра запомнена: "+Path.GetFileName(path)+". Теперь можно выбрать автоматический источник.";}catch(Exception e){status.Text=e.Message;}}
    private void LoadTargets(){
        int old=(targets.SelectedItem as TargetRow)?.Pid??0;var rows=new List<TargetRow>{new(0,"Автоматически")};
        foreach(var p in Process.GetProcesses())using(p){try{if(p.Id!=Environment.ProcessId&&p.MainWindowHandle!=IntPtr.Zero)rows.Add(new(p.Id,$"{p.ProcessName} [{p.Id}]"));}catch{}}
        targets.ItemsSource=rows.OrderBy(r=>r.Pid==0?0:1).ThenBy(r=>r.Label).ToArray();targets.SelectedItem=((TargetRow[])targets.ItemsSource).FirstOrDefault(r=>r.Pid==old)??rows[0];
    }
    private void LoadThresholds(){var w=settings.Warnings??new();overrideColors.IsChecked=w.Enabled;int[] values=[w.FpsRed,w.FpsOrange,w.FpsGreen,w.CpuWarn,w.CpuCritical,w.GpuWarn,w.GpuCritical];for(int i=0;i<values.Length;i++)thresholds[i].Text=values[i].ToString();}
    private async Task ApplyThresholds(){
        if(switching||closing)return;var n=new int[7];for(int i=0;i<n.Length;i++)if(!int.TryParse(thresholds[i].Text,out n[i])){status.Text="Введите целые значения порогов";return;}
        var w=new WarningThresholds(overrideColors.IsChecked==true,n[0],n[1],n[2],n[3],n[4],n[5],n[6]);if(!w.Valid){status.Text="Проверьте порядок и диапазоны порогов";return;}settings=settings with{Warnings=w};SaveSettings();await SwitchSkin();
    }
    private IEnumerable<string> SkinNames(string directory)=>Directory.Exists(directory)?Directory.EnumerateDirectories(directory).Where(d=>!Path.GetFileName(d).StartsWith('.')&&File.Exists(Path.Combine(d,"skin.json"))).Select(Path.GetFileName).OfType<string>():[];
    private string SkinFolder(string name)=>Directory.Exists(Path.Combine(root,name))?Path.Combine(root,name):Path.Combine(SkinPackages.UserRoot,name);
    private void LoadSkins(){
        var names=SkinNames(root).Concat(SkinNames(SkinPackages.UserRoot)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n).ToList();
        string old=skins.SelectedItem as string??settings.Skin,desk=desktopSkins.SelectedItem as string??settings.DesktopSkin;
        loadingSkins=true;try{skins.ItemsSource=names;skins.SelectedItem=names.Contains(old)?old:names.FirstOrDefault();desktopSkins.ItemsSource=names;desktopSkins.SelectedItem=names.Contains(desk)?desk:names.FirstOrDefault();}finally{loadingSkins=false;}
    }
    private async Task ChangeAspect(){if(!ready||switching||closing)return;settings=settings with{PreserveSkinAspect=preserveAspect.IsChecked==true};gallery.Children.Clear();await SwitchSkin();}
    private async Task ImportSkin(){
        if(switching||closing)return;var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Skin ZIP (*.zip)|*.zip"};if(dialog.ShowDialog()!=true)return;
        try{var reserved=SkinNames(root).ToArray();string name=await Task.Run(()=>SkinPackages.Import(dialog.FileName,SkinPackages.UserRoot,reserved));LoadSkins();if(skins.Items.Contains(name))skins.SelectedItem=name;gallery.Children.Clear();status.Text="Импортирован скин: "+name;}catch(Exception e){W.MessageBox.Show(e.Message,"Ошибка импорта");}
    }
    private async Task ExportSkin(){
        if(skins.SelectedItem is not string name)return;var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Skin ZIP (*.zip)|*.zip",FileName=name+".zip"};if(dialog.ShowDialog()!=true)return;
        try{string folder=SkinFolder(name);await Task.Run(()=>SkinPackages.Export(folder,dialog.FileName));status.Text="ZIP сохранён";}catch(Exception e){W.MessageBox.Show(e.Message,"Ошибка экспорта");}
    }
    private async Task SwitchSkin(){
        if(switching||closing||skins.SelectedItem is not string name)return;
        switching=true;rotationChoice.IsEnabled=false;preserveAspect.IsEnabled=false;skins.IsEnabled=false;desktopSkins.IsEnabled=false;
        try{
            string folder=SkinFolder(name);
            var skin=(settings.Warnings??new WarningThresholds()).Apply(SkinOrientation.Adapt(SkinPackages.Read(folder),settings.Rotation,settings.PreserveSkinAspect));
            skin.Validate();
            // Validate and load raster assets before releasing current session.
            using(var check=new Renderer(skin,folder)){} string deskName=desktopSkins.SelectedItem as string??"DeskClock";string deskFolder=SkinFolder(deskName);var desk=(settings.Warnings??new WarningThresholds()).Apply(SkinOrientation.Adapt(SkinPackages.Read(deskFolder),settings.Rotation,settings.PreserveSkinAspect));using(var check=new Renderer(desk,deskFolder)){}
            if(session!=null)await session.DisposeAsync();
            if(closing)return;
            session=new MonitorSession(skin,folder,send.IsChecked==true,settings.FpsRefreshHz,settings.FpsWindowMs,settings.FpsSmoothing,desk,deskFolder,(modes.SelectedItem as ModeRow)?.Mode??ScreenMode.Auto,settings.Rotation);session.ManualPid=(targets.SelectedItem as TargetRow)?.Pid??0;session.SetSources(settings.Sources);session.SetRemembered(settings.RememberedGames);session.Brightness=settings.Brightness;session.ManagePower=settings.OffWhenLocked;session.Blanked=locked&&settings.OffWhenLocked;
            previousRender=-1;previousPixels=null;previousBytes=0;previousTime=0;
            selectedInfo.Text=$"{skin.Width} × {skin.Height} • элементов: {skin.Elements.Length}";
            settings=settings with{Skin=name,DesktopSkin=deskName};SaveSettings();
        }catch(Exception ex){status.Text="Ошибка скина: "+ex.Message;selectedInfo.Text=status.Text;}
        finally{switching=false;rotationChoice.IsEnabled=true;preserveAspect.IsEnabled=true;skins.IsEnabled=true;desktopSkins.IsEnabled=true;if(pendingClose)Close();}
    }
    private void ChangeSettings(){
        if(!ready||closing)return;
        settings=settings with{SendToDisplay=send.IsChecked==true,MinimizeToTray=trayOption.IsChecked==true,FpsRefreshHz=fpsRates.SelectedItem is int hz?hz:10,FpsWindowMs=fpsWindows.SelectedItem is int ms?ms:400,FpsConfigVersion=1,FpsSmoothing=fpsSmooth.IsChecked==true,Mode=(modes.SelectedItem as ModeRow)?.Mode??ScreenMode.Auto,Brightness=(brightnessChoice.SelectedItem as BrightnessRow)?.Value??-1,OffWhenLocked=offLocked.IsChecked==true};
        if(session!=null){session.SendToDisplay=settings.SendToDisplay;session.FpsRefreshHz=settings.FpsRefreshHz;session.FpsWindowMs=settings.FpsWindowMs;session.FpsSmoothing=settings.FpsSmoothing;session.Mode=settings.Mode;session.Brightness=settings.Brightness;session.ManagePower=settings.OffWhenLocked;session.Blanked=locked&&settings.OffWhenLocked;}SaveSettings();
    }
    private void SaveSettings(){if(smokeMode)return;try{GuiSettingsStore.Save(settings);}catch(Exception ex){status.Text="Настройки: "+ex.Message;}}
    private static string Metric(MonitorSnapshot s,string key,string suffix=""){
        return s.Values.TryGetValue(key,out var v)&&v.HasValue&&double.IsFinite(v.Value)?v.Value.ToString("0.#",CultureInfo.CurrentCulture)+suffix:"—";
    }
    private void OnSessionSwitch(object sender,Microsoft.Win32.SessionSwitchEventArgs e){Dispatcher.BeginInvoke(new Action(()=>{if(closing)return;if(e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock)locked=true;else if(e.Reason==Microsoft.Win32.SessionSwitchReason.SessionUnlock)locked=false;else return;if(session!=null)session.Blanked=locked&&settings.OffWhenLocked;}));}
    private void OnPowerMode(object sender,Microsoft.Win32.PowerModeChangedEventArgs e){if(e.Mode==Microsoft.Win32.PowerModes.Resume)Dispatcher.BeginInvoke(new Action(()=>{if(!closing)resumePending=true;}));}
    private void Tick(){if(resumePending&&!switching&&!closing){resumePending=false;_ = SwitchSkin();return;}
        if(session==null||switching||closing)return;
        if(!IsVisible||WindowState==WindowState.Minimized)return; var s=session.Snapshot;modeStatus.Text=s.ActiveMode=="Game"?"Сейчас: игровой экран":"Сейчас: рабочий стол";long now=Environment.TickCount64;
        if(s.RenderCount!=previousRender&&s.Pixels!=null&&IsVisible&&WindowState!=WindowState.Minimized&&tabControl?.SelectedIndex==0){
            if(!ReferenceEquals(previousPixels,s.Pixels)){
                if(previewBitmap==null||previewBitmap.PixelWidth!=s.Width||previewBitmap.PixelHeight!=s.Height){previewBitmap=new WriteableBitmap(s.Width,s.Height,96,96,PixelFormats.Bgr565,null);preview.Source=previewBitmap;preview.MaxWidth=s.Width;preview.MaxHeight=s.Height;} previewBitmap.WritePixels(new Int32Rect(0,0,s.Width,s.Height),s.Pixels,s.Width*2,0);
                previousPixels=s.Pixels;
            }
            previousRender=s.RenderCount;
        }
        if(previousTime!=0&&now-previousTime>=1000){transferRate=(s.Bytes-previousBytes)*1000.0/(now-previousTime)/1024;previousBytes=s.Bytes;previousTime=now;}
        if(previousTime==0){previousTime=now;previousBytes=s.Bytes;}
        status.Text=s.UsbStatus+"   |   "+(elevated?"Администратор":"Обычные права");
        summary.Text=$"FPS OUT   {Metric(s,"game.fps.out")}\nFPS GAME   {Metric(s,"game.fps.game")}\nFG BONUS   {Metric(s,"game.fps.fg_bonus")}\nFPS PRESENT   {Metric(s,"game.fps.presented")}\nCPU   {Metric(s,"cpu.load","%")}   {Metric(s,"cpu.temperature","°C")}\nGPU   {Metric(s,"gpu.load","%")}   {Metric(s,"gpu.temperature","°C")}\nRAM   {Metric(s,"ram.used"," ГиБ")}\nVRAM  {Metric(s,"gpu.vram.used"," ГиБ")}";
        diagnostics.Text=$"USB: {s.UsbStatus}\nТрафик: {transferRate:0.0} КиБ/с\nОтправлено: {s.Bytes:N0} байт\nПрямоугольников: {s.Packets:N0}\nКадров движка: {s.RenderCount:N0}\nДатчиков: {s.Values.Count}\nПриложение: {s.AppName??"—"}\nPresentMon: {(s.CaptureError==null?"нет сообщения об ошибке":"есть сообщение")}\nПрава администратора: {(elevated?"да":"нет")}";
        if(s.Runtime is RuntimeReading m)diagnostics.Text+=$"\n\nCPU SmartScreen: {m.CpuPercent:0.00}%\nRAM (working set): {m.WorkingMiB:0.0} MiB\nRAM (private): {m.PrivateMiB:0.0} MiB\nAllocated: {m.AllocatedMiBPerSecond:0.00} MiB/s\nRender: {m.RenderMs:0.00} ms\nRGB565: {m.EncodeMs:0.00} ms\nSensors: {m.SensorMs:0.00} ms\nUSB batch: {m.UsbMs:0.00} ms\nUnchanged frames: {m.UnchangedFrames}"; diagnostics.Text+="\nMode: "+s.ActiveMode+"\n\n"+s.CpuTemperatureDiagnostic+"\n"+s.CaptureDiagnostic+$"\nFPS age at host write: {(s.FpsWriteAgeMs<0?"n/a":s.FpsWriteAgeMs.ToString("0.0")+" ms")}\nRepaint pixels: {s.RepaintPixels}\nFPS target: {s.FpsTargetHz} Hz\nFPS window: {s.FpsWindow} ms; EMA: {s.FpsSmoothed}\nFPS raw: {Metric(s,"game.fps.raw")} | UI: {Metric(s,"game.fps")}\nFPS host writes: {s.FpsWritesHz:0.0}/s\nRender loop: {s.RenderHz:0.0} Hz"; errors.Text=string.Join("\n",new[]{s.SensorError,s.CaptureError}.Where(x=>!string.IsNullOrWhiteSpace(x)));
        if(tabControl?.SelectedIndex==1)UpdateSensors(false);if(tabControl?.SelectedIndex==3)UpdateHealth(s);
    }
    private void UpdateSensors(bool force){
        long now=Environment.TickCount64;if(session==null||(!force&&now-previousGridUpdate<1000))return;previousGridUpdate=now;
        var snapshot=session.Snapshot;string group=sensorGroup.SelectedItem as string??"Все";string query=search.Text.Trim();string? selected=(sensorGrid.SelectedItem as SensorRow)?.Идентификатор;
        var rows=snapshot.Values.Where(kv=>rawSensors.IsChecked==true||!kv.Key.Contains(".raw.")).Select(kv=>(kv,info:TelemetryCatalog.Describe(kv.Key,snapshot.SensorNames))).Where(x=>(group=="Все"||x.info.Group==group)&&(x.kv.Key.Contains(query,StringComparison.OrdinalIgnoreCase)||x.info.Label.Contains(query,StringComparison.OrdinalIgnoreCase))).OrderBy(x=>x.info.Group).ThenBy(x=>x.info.Label).Select(x=>new SensorRow(x.info.Group,x.info.Label,x.kv.Value?.ToString("0.###",CultureInfo.CurrentCulture)??"—",x.info.Unit,x.kv.Key)).ToArray();
        sensorGrid.ItemsSource=rows;if(selected!=null)sensorGrid.SelectedItem=rows.FirstOrDefault(r=>r.Идентификатор==selected);sensorCount.Text=$"Показано {rows.Length} из {snapshot.Values.Count}";
    }
    private sealed record SensorRow(string Группа,string Датчик,string Значение,string Единица,string Идентификатор);
    private void SetupTray(){
        try{
            tray=new Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Application,Text="SmartScreen",Visible=true};
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("Открыть",null,(_,_)=>Dispatcher.Invoke(ShowWindow));
            menu.Items.Add("Выход",null,(_,_)=>Dispatcher.Invoke(Close));
            tray.ContextMenuStrip=menu;tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(ShowWindow);
        }catch(Exception ex){status.Text="Трей: "+ex.Message;}
    }
    private void ShowWindow(){Show();WindowState=WindowState.Normal;Activate();}
}
internal static class Gui
{
    public static void Run(bool smoke,bool startMinimized=false,int? smokeRotation=null){
        using var instance=new Mutex(true,@"Local\SmartScreen.Gui",out bool first); if(!first){if(smoke){Console.Error.WriteLine("SmartScreen GUI is already running.");Environment.ExitCode=3;}else W.MessageBox.Show("SmartScreen is already running. Check the system tray.","SmartScreen");return;} Exception? error=null;
        var thread=new Thread(()=>{
            try{
                var app=new W.Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                GuiStyle.Apply(app);app.Run(new MainWindow(smoke,startMinimized,smokeRotation));
            }catch(Exception e){error=e;}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(error!=null)throw new Exception("WPF startup failed",error);
    }
}































