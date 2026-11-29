using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using W=System.Windows;
using C=System.Windows.Controls;
namespace SmartScreen;
internal sealed partial class MainWindow
{
    private readonly WrapPanel gallery=new(){Margin=new Thickness(0,8,0,0)};
    private readonly ComboBox galleryRole=new(){ItemsSource=new[]{"Игровой экран","Рабочий стол"},SelectedIndex=0,Width=180};
    private readonly TextBlock galleryStatus=new(){Foreground=Muted,TextWrapping=TextWrapping.Wrap};
    private bool galleryBusy;
    private readonly ComboBox sensorGroup=new(){ItemsSource=new[]{"Все","CPU","GPU","RAM","Диски","Сеть","Игра","Прочее"},SelectedIndex=0,Width=112};
    private readonly C.CheckBox rawSensors=new(){Content="Низкоуровневые датчики",Foreground=TextBrush,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)};
    private readonly ComboBox sourceTarget=new(){DisplayMemberPath="Label",MinWidth=185};
    private readonly ComboBox sourceChoice=new(){DisplayMemberPath="Label",MinWidth=230,MaxWidth=480};
    private readonly TextBlock sourceStatus=new(){Foreground=Muted,TextWrapping=TextWrapping.Wrap};
    private readonly TextBlock sensorCount=new(){Foreground=Muted,Margin=new Thickness(0,4,0,4)};
    private readonly TextBlock[] health=Enumerable.Range(0,4).Select(_=>new TextBlock{Foreground=TextBrush,FontSize=17,TextWrapping=TextWrapping.Wrap}).ToArray();
    private sealed record SourceRow(string Key,string Label);
    private W.UIElement GalleryPage(){
        var panel=Stack();panel.Children.Add(Label("Галерея скинов"));
        panel.Children.Add(new TextBlock{Text="Превью отрисованы движком SmartScreen на демонстрационных данных. Выберите назначение и нажмите на тему.",Foreground=Muted,TextWrapping=TextWrapping.Wrap});
        var tools=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,4)};
        tools.Children.Add(galleryRole);var refresh=new C.Button{Content="Обновить",Padding=new Thickness(10,4,10,4),Margin=new Thickness(8,0,0,0)};refresh.Click+=async(_,_)=>await RefreshGallery();tools.Children.Add(refresh);panel.Children.Add(tools);
        panel.Children.Add(galleryStatus);panel.Children.Add(gallery);return new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
    private async Task RefreshGallery(){
        if(galleryBusy||closing)return;galleryBusy=true;galleryStatus.Text="Генерация превью…";
        try{
            var entries=SkinNames(root).Concat(SkinNames(SkinPackages.UserRoot)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n).Take(100).Select(n=>(Name:n,Folder:SkinFolder(n))).ToArray();
            int rotation=settings.Rotation;bool fit=settings.PreserveSkinAspect;var previews=await Task.Run(()=>entries.Select(e=>{try{return(e.Name,Bytes:SkinPreview.Render(e.Folder,rotation,fit),Error:(string?)null);}catch(Exception ex){return(e.Name,Bytes:(byte[]?)null,Error:ex.Message);}}).ToArray());
            if(closing||rotation!=settings.Rotation||fit!=settings.PreserveSkinAspect)return;gallery.Children.Clear();
            foreach(var item in previews){
                var content=new StackPanel{Width=154};
                if(item.Bytes!=null){using var stream=new MemoryStream(item.Bytes);var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();image.Freeze();content.Children.Add(new C.Image{Source=image,Width=image.PixelWidth>image.PixelHeight?152:128,Height=image.PixelWidth>image.PixelHeight?102:192,Stretch=Stretch.Uniform});}
                else content.Children.Add(new TextBlock{Text="Ошибка превью",Height=192,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.Firebrick});
                content.Children.Add(new TextBlock{Text=item.Name,FontWeight=FontWeights.SemiBold,Foreground=TextBrush,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,8,0,2)});
                var button=new C.Button{Content=content,Background=PanelBrush,BorderBrush=Muted,Padding=new Thickness(8),Margin=new Thickness(0,0,10,10),IsEnabled=item.Bytes!=null,ToolTip=item.Error??"Применить скин"};
                string name=item.Name;button.Click+=(_,_)=>{if(switching||closing)return;var choice=galleryRole.SelectedIndex==1?desktopSkins:skins;choice.SelectedItem=name;if(tabControl!=null)tabControl.SelectedIndex=0;};gallery.Children.Add(button);
            }
            galleryStatus.Text=$"Тем: {previews.Length}. Данные на превью условные.";
        }catch(Exception e){galleryStatus.Text="Ошибка галереи: "+e.Message;}finally{galleryBusy=false;}
    }
    private void InitSources(){
        sourceTarget.ItemsSource=TelemetryCatalog.Targets.Select(kv=>new SourceRow(kv.Key,kv.Value)).ToArray();sourceTarget.SelectedIndex=0;
        sourceTarget.SelectionChanged+=(_,_)=>RefreshSourceChoices();
        sensorGroup.SelectionChanged+=(_,_)=>UpdateSensors(true);rawSensors.Checked+=(_,_)=>UpdateSensors(true);rawSensors.Unchecked+=(_,_)=>UpdateSensors(true);
    }
    private W.UIElement SourceControls(){
        var panel=new StackPanel{Margin=new Thickness(0,10,0,12)};
        panel.Children.Add(Label("Источники телеметрии"));
        panel.Children.Add(new TextBlock{Text="Выбор физического датчика для стандартной метрики. Авто использует штатный алгоритм. Недоступный выбранный источник покажет прочерк.",Foreground=Muted,TextWrapping=TextWrapping.Wrap});
        var row=new WrapPanel{Margin=new Thickness(0,8,0,4)};row.Children.Add(sourceTarget);sourceChoice.Margin=new Thickness(8,0,8,0);row.Children.Add(sourceChoice);
        var refresh=new C.Button{Content="Обновить",Padding=new Thickness(8,4,8,4)};refresh.Click+=(_,_)=>RefreshSourceChoices();row.Children.Add(refresh);
        var apply=new C.Button{Content="Применить",Padding=new Thickness(8,4,8,4),Margin=new Thickness(8,0,0,0)};apply.Click+=(_,_)=>ApplySource();row.Children.Add(apply);panel.Children.Add(row);panel.Children.Add(sourceStatus);return panel;
    }
    private void RefreshSourceChoices(){
        if(sourceTarget.SelectedItem is not SourceRow t)return;
        var snap=session?.Snapshot;var map=settings.Sources;
        string? selected=map?.GetValueOrDefault(t.Key);
        var rows=new List<SourceRow>{new("","Автоматически")};
        if(snap!=null)rows.AddRange(snap.Values.Keys.Where(k=>TelemetryCatalog.Compatible(t.Key,k)).OrderBy(k=>k).Select(k=>new SourceRow(k,TelemetryCatalog.Describe(k,snap.SensorNames).Label+" ["+k+"]")));
        if(!string.IsNullOrEmpty(selected)&&rows.All(r=>r.Key!=selected))rows.Add(new(selected,"Недоступен: "+selected));
        sourceChoice.ItemsSource=rows;sourceChoice.SelectedItem=rows.FirstOrDefault(r=>r.Key==selected)??rows[0];
        sourceStatus.Text=string.IsNullOrEmpty(selected)?"Текущий источник: авто":"Текущий источник: "+selected;
    }
    private void ApplySource(){
        if(sourceTarget.SelectedItem is not SourceRow t||sourceChoice.SelectedItem is not SourceRow s)return;
        var map=new Dictionary<string,string>(settings.Sources??new());
        if(s.Key=="")map.Remove(t.Key);else if(TelemetryCatalog.Compatible(t.Key,s.Key))map[t.Key]=s.Key;else return;
        settings=settings with{Sources=map};session?.SetSources(map);SaveSettings();RefreshSourceChoices();UpdateSensors(true);
    }
    private W.UIElement HealthCards(){
        var row=new WrapPanel{Margin=new Thickness(0,0,0,12)};
        string[] labels=["USB / канал","FPS / захват","Нагрузка SmartScreen","Рендер / датчики"];
        for(int i=0;i<4;i++){var content=new StackPanel{Width=170};content.Children.Add(new TextBlock{Text=labels[i],Foreground=Muted,FontSize=12,Margin=new Thickness(0,0,0,5)});content.Children.Add(health[i]);row.Children.Add(new Border{Background=PanelBrush,CornerRadius=new CornerRadius(8),Padding=new Thickness(12),Margin=new Thickness(0,0,8,8),Child=content});}return row;
    }
    private void UpdateHealth(MonitorSnapshot s){
        health[0].Text=$"{transferRate:0.0} КиБ/с\n{s.UsbStatus}";
        health[1].Text=$"{Metric(s,"game.fps")} FPS\n{s.FpsWritesHz:0.0} записей/с";
        health[2].Text=s.Runtime is RuntimeReading m?$"{m.CpuPercent:0.00}% CPU\n{m.WorkingMiB:0.0} МиБ":"—";
        health[3].Text=s.Runtime is RuntimeReading r?$"{r.RenderMs:0.00} мс\n{r.SensorMs:0.00} мс":"—";
    }
}




