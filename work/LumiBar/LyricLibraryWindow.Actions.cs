using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;

namespace LumiBar;

internal sealed partial class LyricLibraryWindow
{
    private bool _editorPlain,_dialogOpen,_editorSourceVisible,_editorSourceTimed;
    private LyricLibraryEntry? _editorEntry;
    private Grid? _editorPane;
    private ListView? _draftLines;
    private IReadOnlyList<LyricLine>? _structuredDraft;
    private string? _structuredText;
    private InfoBar? _editorError;
    private TextBlock? _batchLabel;
    private Button? _finishBatch,_cancelBatch;

    private ContentDialog Dialog(string title,object content,string? primary=null,string close="取消")=>new()
    {
        XamlRoot=_root.XamlRoot,Title=title,Content=content,PrimaryButtonText=primary??"",
        CloseButtonText=close,DefaultButton=ContentDialogButton.Close
    };

    private bool OperationInProgress=>_busy||_dialogOpen;

    private void SetBusy(bool busy)
    {
        _busy=busy;
        SetInteractionEnabled();
        if(!busy)
        {
            if(_feedbackKind==FeedbackKind.Progress)DismissFeedback();
            FlushPendingRefresh();
        }
    }

    private async Task<ContentDialogResult> ShowDialog(ContentDialog dialog,Action<XamlRoot>? prepare=null)
    {
        if(_dialogOpen||!IsOpen)return ContentDialogResult.None;
        _dialogOpen=true;
        SetInteractionEnabled();
        try
        {
            // A direct open from the music flyout can locate a cached entry
            // before the library's first native layout has attached its root.
            if(!_root.IsLoaded)
            {
                var loaded=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                RoutedEventHandler onLoaded=(_,_)=>loaded.TrySetResult();
                _root.Loaded+=onLoaded;
                try
                {
                    if(!_root.IsLoaded)await loaded.Task.WaitAsync(TimeSpan.FromSeconds(3));
                }
                catch(TimeoutException){return ContentDialogResult.None;}
                finally{_root.Loaded-=onLoaded;}
            }
            if(_root.XamlRoot is not {} root||!IsOpen)return ContentDialogResult.None;
            dialog.XamlRoot=root;
            dialog.RequestedTheme=_root.RequestedTheme;
            prepare?.Invoke(root);
            ApplyLibraryFont(dialog);
            SizeChangedEventHandler resize=(_,_)=>prepare?.Invoke(root);
            if(prepare!=null)_root.SizeChanged+=resize;
            try{return await dialog.ShowAsync();}
            finally{if(prepare!=null)_root.SizeChanged-=resize;}
        }
        finally
        {
            _dialogOpen=false;
            SetInteractionEnabled();
            FlushPendingRefresh();
        }
    }

    private async Task<bool> ConfirmDiscard()
    {
        if(OperationInProgress)
        {
            if(_feedbackKind!=FeedbackKind.Progress)ShowFeedback("请先完成当前歌词操作。");
            return false;
        }
        if(!IsDirty)return true;
        try
        {
            var dialog=Dialog("放弃未保存的歌词？",Ui.Text("当前草稿还没有保存。",13),"放弃草稿","继续编辑");
            return await ShowDialog(dialog)==ContentDialogResult.Primary;
        }
        catch(Exception ex){Fail("无法打开草稿确认，草稿已保留",ex);return false;}
    }

    private Task BeginEditor(LyricLibraryEntry expected)
    {
        if(OperationInProgress||_editor!=null||_multiple)return Task.CompletedTask;
        _editorPlain=expected.HasLyrics&&!expected.Lines!.Any(line=>double.IsFinite(line.Seconds));
        _editorTtml=!_editorPlain&&(expected.HasWords||expected.HasTranslation);
        try
        {
            _original=expected.HasLyrics?LyricDocument.Export(expected.Lines!,_editorTtml):"";
        }
        catch(Exception ex){Fail("打开歌词编辑失败",ex);return Task.CompletedTask;}
        _editorEntry=expected;
        RememberStructuredDraft(expected.Lines,_original);
        _editorSourceTimed=HasTimedLines(expected.Lines);
        _editorSourceVisible=!_editorSourceTimed;
        _editor=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Text=_original,
            FontFamily=Typography.Default};
        AttachTextEscape(_editor,CancelEditor);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_editor,"歌词草稿");
        ScrollViewer.SetVerticalScrollBarVisibility(_editor,ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(_editor,ScrollBarVisibility.Disabled);
        _editorPane=new Grid{RowSpacing=8};
        _editorPane.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
        _editorPane.RowDefinitions.Add(new(){Height=GridLength.Auto});
        _editorPane.Children.Add(_editor);
        _draftLines=new ListView{ItemTemplate=LineTemplate(),SelectionMode=ListViewSelectionMode.Single};
        StyleLibraryList(_draftLines);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_draftLines,"草稿中的歌词行");
        _draftLines.DoubleTapped+=async(_,_)=>await RunAction("逐行调整",EditLine);
        var editSelected=new KeyboardAccelerator{Key=VirtualKey.Enter,ScopeOwner=_draftLines};
        _draftLines.KeyboardAcceleratorPlacementMode=KeyboardAcceleratorPlacementMode.Hidden;
        editSelected.Invoked+=async(_,e)=>{e.Handled=true;await RunAction("逐行调整",EditLine);};
        _draftLines.KeyboardAccelerators.Add(editSelected);
        _editorPane.Children.Add(_draftLines);
        _editorError=new InfoBar{Severity=InfoBarSeverity.Error,IsClosable=true};
        Grid.SetRow(_editorError,1);_editorPane.Children.Add(_editorError);
        _editor.TextChanged+=(_,_)=>EditorSourceChanged();
        _readingStage.Children.Add(_editorPane);
        _timeSlot.Visibility=Visibility.Collapsed;
        ApplyLibraryFont(_editorPane);
        _timelineEmpty.Visibility=Visibility.Collapsed;_emptyAction.Visibility=Visibility.Collapsed;_timeline.Visibility=Visibility.Collapsed;
        UpdateWordInspector();
        UpdateEditorPresentation(expected.Lines);
        if(!_editorSourceVisible&&_timeline.SelectedIndex>=0)_draftLines.SelectedIndex=_timeline.SelectedIndex;
        BuildEditorActions();
        Ui.Enter(_editorPane,Owner.Prefs.Animations&&Ui.SystemAnimationsEnabled,fromPreview:true);
        RestoreEditorFocus();
        return Task.CompletedTask;
    }

    private async Task CancelEditor()
    {
        if(!await ConfirmDiscard())return;
        EndEditor();
        RenderDetail();
        FlushPendingRefresh();
    }

    private void BuildEditorActions()
    {
        _follow.Visibility=Visibility.Collapsed;
        _actions.Children.Clear();
        _actions.Children.Add(ButtonFor("保存歌词",SaveEditor,"保存到歌词库（Ctrl+S）",glyph:"\uE74E",primary:true));
        _actions.Children.Add(ButtonFor("取消编辑",CancelEditor,glyph:"\uE711"));
        if(!_editorPlain)_actions.Children.Add(ButtonFor("逐行调整",EditLine,glyph:"\uE70F"));
        if(!_editorSourceVisible||_editorSourceTimed)
        {
            var label=_editorSourceVisible?"返回逐行视图":_editorTtml?"TTML 源码":"LRC 源码";
            _actions.Children.Add(ButtonFor(label,ToggleEditorSource,glyph:"\uE943"));
        }
        if(_editorSourceVisible&&!_editorPlain&&!_editorTtml)
            _actions.Children.Add(ButtonFor("插入播放时间",CaptureTime,glyph:"\uE823"));
        ShowFeedback(!_editorSourceVisible?"选一行后按 Enter 或双击可调整 · Ctrl+S 保存":
            "Ctrl+Z 撤销 · Ctrl+S 保存");
    }

    private Task ToggleEditorSource()
    {
        if(_editor is not {} editor||OperationInProgress)return Task.CompletedTask;
        List<LyricLine>? lines;
        try{lines=_editorSourceVisible&&!string.IsNullOrWhiteSpace(editor.Text)?ReadEditorLines(editor.Text):null;}
        catch(Exception ex){ShowEditorError("无法切换到逐行视图",ex);return Task.CompletedTask;}
        if(_editorSourceVisible&&!HasTimedLines(lines))
        {
            ShowFeedback("带时间轴的歌词可切换到逐行视图。");
            return Task.CompletedTask;
        }
        _editorSourceVisible=!_editorSourceVisible;
        UpdateEditorPresentation(lines);
        BuildEditorActions();
        RestoreEditorFocus();
        return Task.CompletedTask;
    }

    private static bool HasTimedLines(IReadOnlyList<LyricLine>? lines)=>
        lines?.Any(line=>double.IsFinite(line.Seconds))==true;

    private void EditorSourceChanged()
    {
        if(_editorError!=null)_editorError.IsOpen=false;
        if(!_editorSourceVisible||_editor is not {} editor)return;
        var ttml=LooksLikeTtml(editor.Text);
        var timed=ttml||LooksLikeLrc(editor.Text);
        if(timed==_editorSourceTimed&&ttml==_editorTtml)return;
        _editorSourceTimed=timed;
        _editorTtml=ttml;
        _editorPlain=!timed&&_editorEntry is {HasLyrics:true}&&!HasTimedLines(_editorEntry.Lines);
        UpdateEditorPresentation(null);
        BuildEditorActions();
    }

    private void ShowEditorError(string action,Exception error)
    {
        if(_editorError is not {} feedback){Fail(action,error);return;}
        App.Log("lyric editor",error);
        feedback.Message=error is InvalidOperationException or InvalidDataException or System.Xml.XmlException
            ?$"{action} · {error.Message}":$"{action}，草稿仍在，可以重试。";
        feedback.IsOpen=true;
    }

    private void RestoreEditorFocus(bool afterDialog=false)
    {
        var target=_editorSourceVisible?(Control?)_editor:_draftLines;
        if(target==null)return;
        if(!afterDialog&&target.Focus(FocusState.Programmatic))return;

        // Closing a ContentDialog can restore its prior focus at the end of a UI turn.
        // Defer the explicit editor focus until that native focus work is complete.
        target.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,()=>
        {
            if(IsOpen&&!OperationInProgress&&target==(_editorSourceVisible?(Control?)_editor:_draftLines))
                target.Focus(FocusState.Programmatic);
        });
    }

    private void UpdateEditorPresentation(IReadOnlyList<LyricLine>? lines)
    {
        if(_editor is not {} editor||_draftLines is not {} draftLines)return;
        editor.PlaceholderText=_editorTtml?"输入 TTML 歌词":_editorPlain?"输入歌词原文，每行一句":
            "粘贴歌词原文或 LRC 同步歌词";
        editor.FontFamily=_editorSourceTimed
            ?new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"):Typography.Default;
        editor.Visibility=_editorSourceVisible?Visibility.Visible:Visibility.Collapsed;
        draftLines.Visibility=_editorSourceVisible?Visibility.Collapsed:Visibility.Visible;
        if(!_editorSourceVisible)
        {
            var selected=draftLines.SelectedIndex;
            draftLines.ItemsSource=lines?.Select(line=>new LineRow(Clock(line.Seconds),line.Text,line.Translation,line.TranslationSource)).ToArray();
            if(lines is {Count:>0})draftLines.SelectedIndex=Math.Clamp(selected,0,lines.Count-1);
        }
    }

    private void RefreshCleanEditor(LyricLibraryEntry updated)
    {
        if(_editor==null||IsDirty||updated.Deleted||_editorEntry?.Key!=updated.Key||ReferenceEquals(_editorEntry,updated))return;
        var plain=updated.HasLyrics&&!updated.Lines!.Any(line=>double.IsFinite(line.Seconds));
        var ttml=!plain&&(updated.HasWords||updated.HasTranslation);
        var original=updated.HasLyrics?LyricDocument.Export(updated.Lines!,ttml):"";
        var selection=_editor.SelectionStart;
        var hasTimeline=HasTimedLines(updated.Lines);
        var wasTimeline=HasTimedLines(_editorEntry?.Lines);
        var formatChanged=ttml!=_editorTtml||hasTimeline!=wasTimeline;
        _editorEntry=updated;_editorPlain=plain;_editorTtml=ttml;_editorSourceTimed=hasTimeline;
        if(formatChanged)_editorSourceVisible=!hasTimeline;
        _original=original;
        RememberStructuredDraft(updated.Lines,original);
        if(!string.Equals(LyricDocument.NormalizeNewlines(_editor.Text),LyricDocument.NormalizeNewlines(original),StringComparison.Ordinal))
        {
            _editor.Text=original;
            _editor.Select(Math.Min(selection,_editor.Text.Length),0);
        }
        UpdateEditorPresentation(updated.Lines);
        BuildEditorActions();
        if(formatChanged)RestoreEditorFocus();
    }

    private void EndEditor()
    {
        if(_editorPane!=null)
        {
            _readingStage.Children.Remove(_editorPane);
            _timeSlot.Visibility=Visibility.Visible;
            _renderedKey=null;
        }
        _editorPane=null;_editorError=null;_draftLines=null;_editor=null;_original=null;_editorEntry=null;
        _structuredDraft=null;_structuredText=null;
        _timeline.Visibility=Visibility.Visible;
    }

    private async Task SaveEditor()
    {
        if(_editor is not {} editor||_editorEntry is not {} expected||OperationInProgress)return;
        SetBusy(true);editor.IsReadOnly=true;
        try
        {
            var text=editor.Text;
            var lines=ReadEditorLines(text);
            ShowFeedback("正在保存歌词…",FeedbackKind.Progress);
            var edited=lines.ToArray();
            Task<LyricLibraryEntry> SaveAgainst(LyricLibraryEntry basis)=>Task.Run(()=>
                Service.Library.Replace(basis,basis with{Lines=edited,Source="手动编辑",Instrumental=false,Locked=true,
                    ManualSource=true,AutomaticMatchingRestored=false}));
            LyricLibraryEntry committed;
            try{committed=await SaveAgainst(expected);}
            catch(LyricLibraryConflictException)
            {
                RefreshAfterConflict("保存歌词");
                var latest=await Task.Run(()=>Service.Library.Find(expected.Key));
                if(latest?.Deleted==true)throw new InvalidDataException("这首歌曲已从歌词库移除。草稿仍保留，可以复制后重新导入。");
                if(latest is not {Deleted:false})throw;
                var warning=Ui.Text("这首歌曲在编辑期间更新了歌词。你可以保留草稿，或用这份草稿替换最新版本。",13);
                if(await ShowDialog(Dialog("歌词版本已更新",warning,"保存草稿并替换","继续编辑"))!=ContentDialogResult.Primary)
                {
                    ShowFeedback("继续编辑，草稿已保留。");
                    return;
                }
                try{committed=await SaveAgainst(latest);}
                catch(LyricLibraryConflictException)
                {
                    RefreshAfterConflict("保存歌词");
                    throw new InvalidDataException("确认期间歌词又有更新。草稿仍在，再点保存时可核对最新版本。");
                }
            }
            EndEditor();
            await AfterChange(committed.Key,"歌词已保存");
        }
        catch(Exception ex)
        {
            ClearFeedback();
            ShowEditorError("保存歌词失败",ex);
            if(ex is System.Xml.XmlException xml&&_editor!=null)
            {
                var start=0;
                for(var line=1;line<xml.LineNumber;line++)
                {
                    var next=_editor.Text.IndexOfAny(['\r','\n'],start);
                    if(next<0)break;
                    start=next+1;
                    if(_editor.Text[next]=='\r'&&start<_editor.Text.Length&&_editor.Text[start]=='\n')start++;
                }
                _editorSourceVisible=true;
                UpdateEditorPresentation(null);
                BuildEditorActions();
                _editor.Select(Math.Clamp(start+Math.Max(0,xml.LinePosition-1),0,_editor.Text.Length),0);
            }
            _editor?.Focus(FocusState.Programmatic);
        }
        finally
        {
            editor.IsReadOnly=false;
            SetBusy(false);
            if(ReferenceEquals(_editor,editor)&&IsOpen)RestoreEditorFocus();
        }
    }

    private static bool LooksLikeTtml(string text)
    {
        var opening=text.AsSpan().TrimStart();
        return opening.StartsWith("<tt",StringComparison.OrdinalIgnoreCase)||
            opening.StartsWith("<?xml",StringComparison.OrdinalIgnoreCase);
    }

    private static bool LooksLikeLrc(string text)
    {
        var remaining=text.AsSpan();
        while(!remaining.IsEmpty)
        {
            var end=remaining.IndexOfAny('\r','\n');
            var line=(end<0?remaining:remaining[..end]).TrimStart();
            if(line.Length>1&&line[0]=='['&&char.IsAsciiDigit(line[1]))return true;
            if(end<0)return false;
            remaining=remaining[(end+1)..];
        }
        return false;
    }

    private void RememberStructuredDraft(IReadOnlyList<LyricLine>? lines,string? text)
    {
        _structuredDraft=lines;
        _structuredText=text==null?null:LyricDocument.NormalizeNewlines(text);
    }

    private List<LyricLine> ReadEditorLines(string text)
    {
        if(System.Text.Encoding.UTF8.GetByteCount(text)>1024*1024)throw new InvalidDataException("歌词文件超过 1 MB。");
        var normalized=LyricDocument.NormalizeNewlines(text);
        if(_structuredDraft is {Count:>0} draft&&normalized==_structuredText)
            return draft.ToList();
        if(_editorEntry?.Lines is {Length:>0} original&&normalized==LyricDocument.NormalizeNewlines(_original??""))
            return original.ToList();
        var looksLikeTtml=LooksLikeTtml(normalized);
        var looksLikeLrc=!looksLikeTtml&&LooksLikeLrc(text);
        if(!looksLikeLrc&&!looksLikeTtml&&(_editorPlain||_editorEntry?.HasLyrics==false&&!_editorTtml))
            return LyricDocument.ParsePlain(text,_editorEntry?.Lines);
        var lines=LyricDocument.Parse(text,looksLikeTtml||_editorTtml&&!looksLikeLrc);
        if(_structuredDraft==null)return lines;
        static (double Time,string? Translation) TranslationAnchor(LyricLine line)=>
            (Math.Round(LyricDocument.EditableStart(line),6),line.Translation);
        var previousSources=_structuredDraft
            .Where(line=>line.TranslationSource!=null&&!string.IsNullOrWhiteSpace(line.Translation))
            .GroupBy(TranslationAnchor).Where(group=>group.Count()==1)
            .ToDictionary(group=>group.Key,group=>group.Single().TranslationSource);
        for(var index=0;index<lines.Count;index++)
        {
            var line=lines[index];
            if(line.TranslationSource==null&&previousSources.TryGetValue(TranslationAnchor(line),out var source))
                lines[index]=line with{TranslationSource=source};
        }
        return lines;
    }

    private Task CaptureTime()
    {
        if(OperationInProgress||_editorTtml)return Task.CompletedTask;
        if(_editor==null||Owner.Track is not {} track||track.Key!=_editorEntry?.Key)
        {ShowFeedback("播放正在编辑的歌曲后，可以插入播放时间。");return Task.CompletedTask;}
        var position=Math.Max(0,track.LivePosition+Owner.CurrentLyricsOffset);
        var stamp=TimeSpan.FromMilliseconds(Math.Round(position*1000));
        var marker=FormattableString.Invariant($"[{(int)stamp.TotalMinutes:00}:{stamp.Seconds:00}.{stamp.Milliseconds:000}]");
        var index=_editor.SelectionStart;
        _editor.SelectedText=marker;_editor.Select(index+marker.Length,0);
        _editor.Focus(FocusState.Programmatic);
        return Task.CompletedTask;
    }

    private async Task EditLine()
    {
        if(_editor is not {} editor||OperationInProgress||_editorPlain)return;
        SetBusy(true);
        try
        {
            var lines=string.IsNullOrWhiteSpace(editor.Text)?[]:ReadEditorLines(editor.Text);
            if(lines.Any(line=>!double.IsFinite(line.Seconds)))
            {
                ShowFeedback("纯文本歌词没有时间轴。可在编辑框粘贴 LRC 同步歌词。");
                return;
            }
            var drafts=new Dictionary<int,LineDraft>();
            var selection=new ComboBox{HorizontalAlignment=HorizontalAlignment.Stretch};
            foreach(var line in lines)
                selection.Items.Add($"{Clock(line.Seconds)}  {line.Text.Replace("\n"," ")}");
            selection.Items.Add("新增一行");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(selection,"选择歌词行");
            var time=new NumberBox{Header="入唱时间（秒）",Minimum=0,Maximum=86400,SmallChange=.1,
                ValidationMode=NumberBoxValidationMode.Disabled,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Inline,
                NumberFormatter=new Windows.Globalization.NumberFormatting.DecimalFormatter{IntegerDigits=1,FractionDigits=3}};
            var text=new TextBox{Header="原文",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MaxHeight=90};
            var translation=new TextBox{Header="译文",TextWrapping=TextWrapping.Wrap};
            var words=new TextBox{Header="逐字时间",PlaceholderText="开始秒 | 结束秒 | 文字",AcceptsReturn=true,
                TextWrapping=TextWrapping.Wrap,MinHeight=72,MaxHeight=122};
            var content=Ui.Stack(10);
            var timeError=new InfoBar{Severity=InfoBarSeverity.Error,IsClosable=false};
            var textError=new InfoBar{Severity=InfoBarSeverity.Error,IsClosable=false};
            var wordError=new InfoBar{Severity=InfoBarSeverity.Error,IsClosable=false};
            var removeError=new InfoBar{Severity=InfoBarSeverity.Error,IsClosable=false};
            var remove=new CheckBox{Content="删除这一行"};
            var capture=new Button{Content="用当前播放位置"};
            ConfigureButton(capture,"填入当前曲目的播放时间");
            bool CanCapture()=>_editorEntry!=null&&Owner.Track?.Key==_editorEntry.Key;
            var captureState=editor.DispatcherQueue.CreateTimer();
            captureState.Interval=TimeSpan.FromMilliseconds(250);
            captureState.Tick+=(_,_)=>capture.IsEnabled=CanCapture();
            capture.Click+=(_,_)=>
            {
                if(CanCapture()&&Owner.Track is {} track)time.Value=Math.Max(0,track.LivePosition+Owner.CurrentLyricsOffset);
            };
            var timeGroup=new Grid{ColumnSpacing=8};
            timeGroup.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            timeGroup.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            timeGroup.Children.Add(time);
            capture.VerticalAlignment=VerticalAlignment.Bottom;Grid.SetColumn(capture,1);timeGroup.Children.Add(capture);
            var navigation=new Grid{ColumnSpacing=6};
            navigation.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            navigation.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            navigation.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            navigation.Children.Add(selection);
            Button StepLine(string glyph,string label,int step,int column)
            {
                var button=Ui.IconButton(glyph,label,(_,_)=>
                    selection.SelectedIndex=Math.Clamp(selection.SelectedIndex+step,0,selection.Items.Count-1));
                button.Width=button.Height=32;
                button.MinWidth=button.MinHeight=0;
                Grid.SetColumn(button,column);
                navigation.Children.Add(button);
                return button;
            }
            var previousLine=StepLine("\uE70E","上一句",-1,1);
            var nextLine=StepLine("\uE70D","下一句",1,2);
            var protectedHint=Ui.Text("这行原文与逐字时间绑定，可展开逐字时间编辑。",11,.78);
            var wordFields=Ui.Stack(6);
            wordFields.Children.Add(words);
            wordFields.Children.Add(Ui.Text(
                "时间相对这一句的起点。无时间的字用 || 开头。清空逐字时间后，可以直接修改原文。",11,.8));
            wordFields.Children.Add(wordError);
            var advanced=new Expander{Header="逐字时间",Content=wordFields,HorizontalAlignment=HorizontalAlignment.Stretch};

            content.Children.Add(navigation);content.Children.Add(timeGroup);content.Children.Add(timeError);
            content.Children.Add(text);content.Children.Add(protectedHint);content.Children.Add(textError);content.Children.Add(translation);
            content.Children.Add(advanced);content.Children.Add(remove);content.Children.Add(removeError);

            string? invalidOriginal=null,invalidWords=null;
            var loadingSelection=false;
            void UpdateWordProtection()
            {
                text.IsReadOnly=!string.IsNullOrWhiteSpace(words.Text);
                protectedHint.Visibility=text.IsReadOnly?Visibility.Visible:Visibility.Collapsed;
            }
            time.ValueChanged+=(_,_)=>
            {
                if(!loadingSelection&&TryReadTime(time.Text,out _))timeError.IsOpen=false;
            };
            text.TextChanged+=(_,_)=>{if(!loadingSelection&&text.Text!=invalidOriginal)textError.IsOpen=false;};
            words.TextChanged+=(_,_)=>
            {
                if(!loadingSelection&&words.Text!=invalidWords)wordError.IsOpen=false;
                UpdateWordProtection();
            };
            remove.Unchecked+=(_,_)=>{if(remove.IsChecked!=true)removeError.IsOpen=false;};
            var scroll=new ScrollViewer{Content=content,MaxHeight=458};
            var dialog=Dialog("逐行调整歌词",scroll,"应用到草稿");
            dialog.DefaultButton=ContentDialogButton.Primary;
            var selectedIndex=-1;
            List<LyricLine>? updated=null;
            LineDraft Original(int index)
            {
                var line=index<lines.Count?lines[index]:null;
                var start=line==null?0:LyricDocument.EditableStart(line);
                return new LineDraft(start.ToString("0.#########",System.Globalization.CultureInfo.CurrentCulture),
                    line?.Text??"",line?.Translation??"",line==null?"":LyricDocument.EditableWords(line),false);
            }
            void SaveSelection()
            {
                if(selectedIndex<0)return;
                var current=new LineDraft(time.Text,LyricDocument.NormalizeNewlines(text.Text),
                    LyricDocument.NormalizeNewlines(translation.Text),LyricDocument.NormalizeNewlines(words.Text),remove.IsChecked==true);
                var initial=Original(selectedIndex);
                if(!drafts.ContainsKey(selectedIndex)&&!loadingSelection&&
                    double.TryParse(current.Time,out var currentTime)&&double.TryParse(initial.Time,out var initialTime)&&
                    Math.Abs(currentTime-initialTime)<.0005)
                    current=current with{Time=initial.Time};
                if(current==initial)drafts.Remove(selectedIndex);else drafts[selectedIndex]=current;
            }
            void ShowSelected(int index)
            {
                selectedIndex=index;
                var draft=drafts.GetValueOrDefault(index)??Original(index);
                time.Text=draft.Time;
                text.Text=draft.Text;
                translation.Text=draft.Translation;
                words.Text=draft.Words;
                UpdateWordProtection();
                timeError.IsOpen=textError.IsOpen=wordError.IsOpen=removeError.IsOpen=false;
                remove.IsEnabled=index<lines.Count;remove.IsChecked=draft.Remove;
                previousLine.IsEnabled=index>0;
                nextLine.IsEnabled=index<selection.Items.Count-1;
            }
            selection.SelectionChanged+=(_,_)=>
            {
                if(loadingSelection||selection.SelectedIndex<0)return;
                SaveSelection();
                ShowSelected(selection.SelectedIndex);
            };
            var selected=_editorSourceVisible?_timeline.SelectedIndex:_draftLines?.SelectedIndex??-1;
            selection.SelectedIndex=Math.Clamp(selected,0,lines.Count);
            dialog.PrimaryButtonClick+=(_,eventArgs)=>
            {
                SaveSelection();
                void Error(int index,InfoBar bar,Control input,string message)
                {
                    loadingSelection=true;
                    try
                    {
                        selection.SelectedIndex=index;
                        ShowSelected(index);
                    }
                    finally{loadingSelection=false;}
                    if(bar==textError)invalidOriginal=text.Text;
                    if(bar==wordError){invalidWords=words.Text;advanced.IsExpanded=true;}
                    bar.Message=message;bar.IsOpen=true;eventArgs.Cancel=true;
                    input.DispatcherQueue.TryEnqueue(()=>input.Focus(FocusState.Programmatic));
                }
                var result=new List<LyricLine>(lines.Count+1);
                for(var index=0;index<=lines.Count;index++)
                {
                    var previous=index<lines.Count?lines[index]:null;
                    if(!drafts.TryGetValue(index,out var draft))
                    {
                        if(previous!=null)result.Add(previous);
                        continue;
                    }
                    if(draft.Remove)continue;
                    if(!TryReadTime(draft.Time,out var seconds))
                    {
                        Error(index,timeError,time,"请输入 0 到 86400 之间的秒数。");
                        return;
                    }
                    try{result.Add(LyricDocument.EditedLine(seconds,draft.Text,draft.Translation,draft.Words,previous));}
                    catch(InvalidDataException ex)
                    {
                        if(ex.Message.Contains("逐字",StringComparison.Ordinal))Error(index,wordError,words,ex.Message);
                        else Error(index,textError,text,ex.Message);
                        return;
                    }
                }
                if(result.Count==0&&drafts.Count>0)
                {
                    var index=Math.Clamp(selectedIndex,0,Math.Max(0,lines.Count-1));
                    Error(index,removeError,remove,"请保留一行歌词。要移除整首歌词，请退出编辑并使用「清空歌词并重搜」。");
                    return;
                }
                updated=result.OrderBy(line=>line.Seconds).ToList();
            };
            capture.IsEnabled=CanCapture();
            captureState.Start();
            ContentDialogResult dialogResult;
            try
            {
                dialogResult=await ShowDialog(dialog,root=>scroll.MaxHeight=Math.Clamp(root.Size.Height-156,220,458));
            }
            finally{captureState.Stop();}
            if(dialogResult!=ContentDialogResult.Primary||updated==null||drafts.Count==0)return;
            var ttml=_editorTtml||updated.Any(line=>line.Words is {Count:>0}||!string.IsNullOrWhiteSpace(line.Translation));
            var hadTtml=_editorTtml;
            var draftText=updated.Count==0?"":LyricDocument.Export(updated,ttml);
            editor.SelectAll();
            editor.SelectedText=draftText;
            RememberStructuredDraft(updated,draftText);
            if(!HasTimedLines(lines)||ttml&&!hadTtml)_editorSourceVisible=false;
            _editorTtml=ttml;
            _editorSourceTimed=HasTimedLines(updated);
            UpdateEditorPresentation(updated);
            BuildEditorActions();
            ShowFeedback("已更新草稿。点「保存歌词」写入曲库。");
        }
        catch(Exception ex){ShowEditorError("无法打开逐行调整",ex);}
        finally
        {
            SetBusy(false);
            if(ReferenceEquals(_editor,editor)&&IsOpen)RestoreEditorFocus(afterDialog:true);
        }
    }

    private static bool TryReadTime(string? value,out double seconds)=>
        double.TryParse(value,out seconds)&&double.IsFinite(seconds)&&seconds is >=0 and <=86400;

    private sealed record LineDraft(string Time,string Text,string Translation,string Words,bool Remove);

    private async Task CandidateDialog(LyricLibraryEntry track,bool temporary=false,bool reloadPlayback=true)
    {
        if(OperationInProgress||_editor!=null)return;
        SetBusy(true);
        var import=false;
        try
        {
            var root=new Grid{RowSpacing=6};
            for(var row=0;row<3;row++)root.RowDefinitions.Add(new(){Height=GridLength.Auto});
            root.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
            var title=new TextBox{Header="歌名",Text=track.Title,MinWidth=0};
            var artist=new TextBox{Header="歌手",Text=track.Artist,MinWidth=0};
            var fields=new Grid{ColumnSpacing=8};
            fields.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});
            fields.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});
            fields.Children.Add(title);Grid.SetColumn(artist,1);fields.Children.Add(artist);
            var reload=new Button{Content="查找本地"};
            var online=new Button{Content="联网搜索"};
            var autoMatch=new Button{Content="自动匹配"};
            var automaticHelp=new Border{Background=new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0,0,0,0)),
                Child=autoMatch};
            ConfigureButton(reload,"只查看这首歌的本地版本");
            ConfigureButton(online,"按输入的歌名和歌手查找在线来源");
            ConfigureButton(autoMatch,"按原曲信息选择可自动应用的更高分版本");
            var searchButtons=new Grid{ColumnSpacing=6};
            foreach(var button in new[]{online,autoMatch,reload})
            {
                button.HorizontalAlignment=HorizontalAlignment.Stretch;
                button.Padding=new Thickness(6,5,6,5);
                button.MinWidth=0;
                FrameworkElement action=ReferenceEquals(button,autoMatch)?automaticHelp:button;
                Grid.SetColumn(action,searchButtons.ColumnDefinitions.Count);
                searchButtons.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
                searchButtons.Children.Add(action);
            }
            var status=Ui.Text("",12,.88);
            status.MaxLines=2;status.TextTrimming=TextTrimming.CharacterEllipsis;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetLiveSetting(status,Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
            var loading=new ProgressBar{IsIndeterminate=true,Visibility=Visibility.Collapsed};
            var progress=Ui.Stack(4);progress.Children.Add(status);progress.Children.Add(loading);
            var list=new ListView{SelectionMode=ListViewSelectionMode.Single,ItemTemplate=CandidateTemplate()};
            StyleLibraryList(list);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(list,"歌词候选版本");
            var explanation=Ui.Text("",12,.9);
            explanation.Margin=new Thickness(6,3,6,5);
            explanation.Tag="lyric-candidate-score";
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(explanation,"LyricCandidateScore");
            var preview=new ListView{SelectionMode=ListViewSelectionMode.None,ItemTemplate=LineTemplate()};
            StyleLibraryList(preview);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(preview,"完整歌词预览");
            var results=new Grid{RowSpacing=6};
            var guidance=Ui.Stack(8);
            guidance.VerticalAlignment=VerticalAlignment.Center;
            guidance.HorizontalAlignment=HorizontalAlignment.Center;
            guidance.Visibility=Visibility.Collapsed;
            guidance.Tag="candidate-empty-guidance";
            var guidanceText=Ui.Text("按 Enter 搜索当前条件",13,.86);
            guidanceText.TextAlignment=TextAlignment.Center;
            guidance.Children.Add(EmptyGlyph("\uE721"));
            guidance.Children.Add(guidanceText);
            results.RowDefinitions.Add(new(){Height=GridLength.Auto});
            results.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
            var previewBody=new Grid();
            previewBody.RowDefinitions.Add(new(){Height=GridLength.Auto});
            previewBody.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
            previewBody.Children.Add(explanation);
            Grid.SetRow(preview,1);
            previewBody.Children.Add(preview);
            var previewSurface=Ui.SoftPanel(previewBody,5);
            Grid.SetRow(previewSurface,1);
            results.Children.Add(list);results.Children.Add(previewSurface);
            results.Visibility=Visibility.Collapsed;
            root.Children.Add(fields);
            Grid.SetRow(searchButtons,1);root.Children.Add(searchButtons);
            Grid.SetRow(progress,2);root.Children.Add(progress);
            Grid.SetRow(results,3);root.Children.Add(results);
            Grid.SetRow(guidance,3);root.Children.Add(guidance);
            var dialog=Dialog("选择歌词来源",root,"选用并锁定");
            dialog.DefaultButton=ContentDialogButton.None;
            dialog.Resources["ContentDialogMaxWidth"]=564d;
            dialog.Resources["ContentDialogPadding"]=new Thickness(20,12,20,12);
            dialog.Resources["ContentDialogTitleMargin"]=new Thickness(0,0,0,8);
            dialog.Resources["ContentDialogTopOverlay"]=Ui.Brush(Microsoft.UI.Colors.Transparent);
            dialog.Resources["ContentDialogSeparatorThickness"]=new Thickness(0);
            if(!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
            {
                dialog.Resources["ButtonBackgroundPointerOver"]=Ui.AccentBrush(42);
                dialog.Resources["ButtonBackgroundPressed"]=Ui.AccentBrush(64);
            }
            dialog.SecondaryButtonText="导入文件";
            ToolTipService.SetToolTip(status,"匹配度满分 100。排序分还计入录音版本、时间轴、逐字时间和译文。");
            dialog.IsPrimaryButtonEnabled=false;
            LyricCandidate[] candidates=[];
            var scoreReference=track;
            LyricCandidate? autoChosen=null;
            CancellationTokenSource? activeSearch=null;
            var resultsCurrent=false;
            var resultHeight=480d;
            var expanded=false;
            void UpdateCandidateHeight()
            {
                var showingResults=results.Visibility==Visibility.Visible;
                expanded|=showingResults;
                root.Height=expanded?resultHeight:double.NaN;
                guidance.Visibility=expanded&&!showingResults?Visibility.Visible:Visibility.Collapsed;
            }
            void Cancel()
            {
                var active=activeSearch;
                activeSearch=null;
                active?.Cancel();
            }
            bool CanAutoApply()=>!temporary&&!track.Deleted&&!track.Instrumental&&
                !track.IsAdjusted(TrackLyricTiming.Get(Owner.Prefs.LyricsOffsets,track.Key));
            void SetSearchIdle()
            {
                loading.Visibility=Visibility.Collapsed;
                reload.IsEnabled=online.IsEnabled=true;
                autoMatch.IsEnabled=CanAutoApply();
                var help=temporary?"先选择一个版本或导入歌词。":
                    autoMatch.IsEnabled?"按原曲信息匹配。现有歌词只会在找到更好的同一录音时更新。":
                    TrackLyricTiming.Get(Owner.Prefs.LyricsOffsets,track.Key)!=0?"请先将这首歌的同步偏移归零，或手动选择版本。":
                    track.Instrumental?"请先取消纯音乐标记，或手动选择版本。":"歌词已有保护。可手动选版本，或在更多操作中恢复自动匹配。";
                ToolTipService.SetToolTip(autoMatch,help);
                ToolTipService.SetToolTip(automaticHelp,help);
            }
            async Task Search(bool remote,bool autoApply=false,bool fallbackWhenEmpty=false)
            {
                Cancel();
                using var request=new CancellationTokenSource();
                activeSearch=request;
                var terms=new LyricSearchTerms(title.Text.Trim(),artist.Text.Trim());
                resultsCurrent=false;
                dialog.IsPrimaryButtonEnabled=false;
                loading.Visibility=Visibility.Visible;
                reload.IsEnabled=online.IsEnabled=autoMatch.IsEnabled=false;
                status.Text=autoApply?"正在按原曲信息自动匹配…":remote?"正在查询在线歌词…":"正在读取本地版本…";
                guidanceText.Text="正在查找歌词版本…";
                try
                {
                    if(autoApply)
                    {
                        if(!CanAutoApply())
                        {
                            status.Text="这首歌已有受保护的歌词或同步设置，可以手动选择版本。";
                            return;
                        }
                        var (best,message)=await LyricsService.MatchOnline(track,Owner.Prefs.AutoWordLyrics,request.Token,keepExisting:true);
                        if(activeSearch!=request||request.IsCancellationRequested)return;
                        if(best==null){status.Text=message;return;}
                        autoChosen=best;
                        dialog.Hide();
                        return;
                    }
                    var reference=terms.Reference(track);
                    var (found,partial)=await Task.Run(()=>Service.SearchCandidates(track,terms,remote,request.Token),request.Token);
                    if(activeSearch!=request||request.IsCancellationRequested)return;
                    if(fallbackWhenEmpty&&found.Length==0){await Search(true);return;}
                    scoreReference=reference;
                    candidates=found;
                    resultsCurrent=true;
                    status.Text=found.Length==0
                        ?partial?"部分来源暂不可用，可以重试。":remote?"没找到版本。可以修改歌名或歌手后再搜。":"本地没有其他版本。可以联网搜索。"
                        :partial?$"找到 {found.Length} 个版本，部分来源暂不可用。":$"找到 {found.Length} 个版本";
                    list.ItemsSource=found.Select(candidate=>
                    {
                        var score=LyricMatchScore.Compare(reference,candidate);
                        var synced=candidate.Lines.Any(line=>double.IsFinite(line.Seconds));
                        var timing=candidate.Lines.Any(LyricMatchScore.HasWordTiming)?"逐字":synced?"逐行":"纯文本";
                        var translated=candidate.Lines.Any(line=>!string.IsNullOrWhiteSpace(line.Translation))?"译文":null;
                        var rank=LyricMatchScore.RankValue(reference,candidate);
                        return new CandidateRow($"{rank}",score.Automatic?"自动推荐":score.Percent<35?"弱匹配":"排序分",candidate.Title,
                            string.Join(" · ",new[]{candidate.Source,candidate.Artist,timing,translated}.Where(value=>!string.IsNullOrWhiteSpace(value))));
                    }).ToArray();
                    results.Visibility=found.Length>0?Visibility.Visible:Visibility.Collapsed;
                    guidanceText.Text="可以修改歌名或歌手，再重新搜索。";
                    UpdateCandidateHeight();
                    if(found.Length>0){list.SelectedIndex=0;UpdatePreview();}
                    else {explanation.Text="选择一个版本查看匹配依据。";preview.ItemsSource=null;}
                }
                catch(OperationCanceledException) when(request.IsCancellationRequested){}
                catch(Exception ex)
                {
                    if(activeSearch==request)
                    {
                        status.Text=remote?"在线歌词暂时无法查询，可以重试。":"读取本地版本失败，可以重试。";
                        guidanceText.Text="暂时没有可预览的结果。";
                    }
                    App.Log("lyric library candidates",ex);
                }
                finally
                {
                    if(activeSearch==request)
                    {
                        activeSearch=null;
                        SetSearchIdle();
                    }
                }
            }
            void QueryChanged()
            {
                Cancel();
                SetSearchIdle();
                resultsCurrent=false;
                dialog.IsPrimaryButtonEnabled=false;
                candidates=[];
                list.ItemsSource=null;
                preview.ItemsSource=null;
                results.Visibility=Visibility.Collapsed;
                UpdateCandidateHeight();
                guidanceText.Text="按 Enter 或点「联网搜索」查看新结果。";
                status.Text=expanded?"搜索条件已更新。":guidanceText.Text;
            }
            title.TextChanged+=(_,_)=>QueryChanged();
            artist.TextChanged+=(_,_)=>QueryChanged();
            AttachTextShortcut(title,Windows.System.VirtualKey.Enter,"联网搜索",()=>Search(true));
            AttachTextShortcut(artist,Windows.System.VirtualKey.Enter,"联网搜索",()=>Search(true));
            reload.Click+=async(_,_)=>await Search(false);
            online.Click+=async(_,_)=>await Search(true);
            autoMatch.Click+=async(_,_)=>await Search(true,autoApply:true);
            void UpdatePreview()
            {
                var index=list.SelectedIndex;
                var selected=index>=0&&index<candidates.Length;
                dialog.IsPrimaryButtonEnabled=selected&&resultsCurrent;
                if(!selected)
                {
                    explanation.Text="选择一个版本查看匹配依据。";preview.ItemsSource=null;
                    return;
                }
                var candidate=candidates[index];
                var score=LyricMatchScore.Compare(scoreReference,candidate);
                var rank=LyricMatchScore.RankValue(scoreReference,candidate);
                var weighting=rank-score.Percent;
                explanation.Text=$"排序分 {rank} · 匹配度 {score.Percent}/100 · 加权 {weighting:+0;-0;0}\n{score.Reason}";
                var rows=candidate.Lines.Select(line=>new LineRow(Clock(line.Seconds),line.Text,line.Translation,line.TranslationSource)).ToArray();
                preview.ItemsSource=rows;
                if(rows.Length>0)preview.ScrollIntoView(rows[0],ScrollIntoViewAlignment.Leading);
            }
            list.SelectionChanged+=(_,_)=>UpdatePreview();
            dialog.Opened+=async(_,_)=>await Search(false,fallbackWhenEmpty:true);
            dialog.Closed+=(_,_)=>Cancel();
            var dialogResult=await ShowDialog(dialog,xamlRoot=>
            {
                var width=xamlRoot.Size.Width;
                root.Width=width>0?Math.Clamp(width-70,230,512):512;
                var height=xamlRoot.Size.Height;
                // Each source uses about 55 DIP. Leave room for the pinned score and
                // bilingual preview in short windows; a single source still sizes to content.
                resultHeight=height>0?Math.Clamp(height-146,240,480):480;
                list.MaxHeight=Math.Clamp(resultHeight-264,55,168);
                UpdateCandidateHeight();
            });
            import=dialogResult==ContentDialogResult.Secondary;
            if(autoChosen is {} matched)
            {
                if(!CanAutoApply())return;
                await Commit(track,track with{Lines=matched.Lines,Source=LyricsService.LyricStatus(matched),
                    AutomaticMatchRevision=LyricMatchScore.AutomaticMatchRevision},$"已自动匹配：{matched.Source}",reloadPlayback);
                return;
            }
            if(dialogResult!=ContentDialogResult.Primary)return;
            var index=list.SelectedIndex;
            if(index<0||index>=candidates.Length)return;
            var chosen=candidates[index];
            var expected=await ResolveExplicitTrack(track,temporary);
            await Commit(expected,expected with{Lines=chosen.Lines,Source=LyricsService.LyricStatus(chosen),
                ManualSource=true,Locked=true,Instrumental=false,AutomaticMatchingRestored=false},"已选用并锁定歌词",reloadPlayback);
        }
        catch(LyricLibraryConflictException){RefreshAfterConflict("切换歌词");}
        catch(Exception ex){Fail("切换歌词失败",ex);}
        finally{SetBusy(false);}
        if(import)await Import(track,temporary,reloadPlayback);
    }

    private Task<LyricLibraryEntry> ResolveExplicitTrack(LyricLibraryEntry track,bool temporary)
    {
        if(!temporary)return Task.FromResult(track);
        return Task.Run(()=>
        {
            if(Service.Library.Find(track.Key) is {} saved)
            {
                if(!ReferenceEquals(track,saved))throw new LyricLibraryConflictException();
                return saved;
            }
            var entry=Service.Library.Observe(track.Key,track.Title,track.Artist,track.Album,track.Player,track.Duration,
                track.ConfirmedBrowserMusic);
            if(entry.Deleted||entry.HasLyrics||entry.ExplicitlyManaged)throw new LyricLibraryConflictException();
            return entry;
        });
    }

    private Task Import(LyricLibraryEntry track)=>Import(track,temporary:false);

    private async Task Import(LyricLibraryEntry track,bool temporary,bool reloadPlayback=true)
    {
        if(OperationInProgress||_editor!=null)return;
        SetBusy(true);
        try
        {
            var picker=new FileOpenPicker();
            picker.FileTypeFilter.Add(".lrc");picker.FileTypeFilter.Add(".ttml");picker.FileTypeFilter.Add(".txt");
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file=await picker.PickSingleFileAsync();if(file==null)return;
            if((await file.GetBasicPropertiesAsync()).Size>1024*1024)throw new InvalidDataException("文件超过 1 MB。");
            var content=await FileIO.ReadTextAsync(file);
            var ttml=file.FileType.Equals(".ttml",StringComparison.OrdinalIgnoreCase);
            var plain=file.FileType.Equals(".txt",StringComparison.OrdinalIgnoreCase);
            var lines=plain?LyricDocument.ParsePlain(content):LyricDocument.Parse(content,ttml);
            var expected=await ResolveExplicitTrack(track,temporary);
            await Commit(expected,expected with{Lines=lines.ToArray(),Source=ttml?"本地 TTML 歌词":plain?"本地文本歌词":"本地 LRC 歌词",
                ManualSource=true,Instrumental=false,Locked=true,AutomaticMatchingRestored=false},"歌词已导入",reloadPlayback);
        }
        catch(LyricLibraryConflictException){RefreshAfterConflict("导入歌词");}
        catch(Exception ex){Fail("导入歌词失败",ex);}
        finally{SetBusy(false);}
    }

    private Task Copy(LyricLibraryEntry expected)
    {
        try
        {
            var data=new DataPackage();data.SetText(string.Join(Environment.NewLine,expected.Lines!.Select(line=>
                string.IsNullOrWhiteSpace(line.Translation)?line.Text:line.Text+Environment.NewLine+line.Translation)));
            Clipboard.SetContent(data);ShowFeedback("歌词已复制");
        }
        catch(Exception ex){Fail("复制失败",ex);}
        return Task.CompletedTask;
    }

    private async Task Export(LyricLibraryEntry expected)
    {
        if(OperationInProgress||_editor!=null)return;
        SetBusy(true);
        try
        {
            var picker=new FileSavePicker{SuggestedFileName=SafeFileName(expected.Title)};
            if(expected.Lines!.Any(line=>double.IsFinite(line.Seconds)))
            {
                picker.FileTypeChoices.Add("逐行同步歌词",new[]{".lrc"});
                picker.FileTypeChoices.Add(expected.HasWords||expected.HasTranslation?"逐字歌词与译文 TTML":"同步歌词 TTML",new[]{".ttml"});
            }
            else picker.FileTypeChoices.Add("歌词文本",new[]{".txt"});
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file=await picker.PickSaveFileAsync();if(file==null)return;
            var text=LyricDocument.Export(expected.Lines!,file.FileType.Equals(".ttml",StringComparison.OrdinalIgnoreCase));
            await FileIO.WriteTextAsync(file,text);ShowFeedback("歌词已导出");
        }
        catch(Exception ex){Fail("导出歌词失败",ex);}
        finally{SetBusy(false);}
    }

    private static string SafeFileName(string title)
    {
        var invalid=Path.GetInvalidFileNameChars();
        var name=new string(title.Where(c=>!invalid.Contains(c)).Take(100).ToArray()).Trim(' ','.');
        return name.Length==0?"歌词":name;
    }

    private async Task Change(LyricLibraryEntry expected,LyricLibraryEntry replacement,string success,bool keepSelection=false)
    {
        if(OperationInProgress||_editor!=null)return;
        SetBusy(true);
        try{await Commit(expected,replacement,success,keepSelection:keepSelection);}
        catch(LyricLibraryConflictException){RefreshAfterConflict("修改歌词");}
        catch(Exception ex){Fail("修改歌词失败",ex);}
        finally{SetBusy(false);}
    }

    private Task ToggleInstrumental(LyricLibraryEntry entry,bool keepSelection=false)=>
        Change(entry,entry with{Instrumental=!entry.Instrumental},
            entry.Instrumental?$"《{entry.Title}》已取消纯音乐标记":$"《{entry.Title}》已标记为纯音乐",keepSelection);

    private async Task Commit(LyricLibraryEntry expected,LyricLibraryEntry replacement,string success,bool reloadPlayback=true,bool keepSelection=false)
    {
        var entry=await Task.Run(()=>Service.Library.Replace(expected,replacement));
        await AfterChange(entry.Key,success,reloadPlayback,keepSelection:keepSelection);
    }

    private async Task AfterChange(string? key,string feedback,bool reloadPlayback=true,bool keepSelection=false,
        FeedbackKind kind=FeedbackKind.Notice)
    {
        await RefreshEntries(keepSelection?null:key,force:true,keepSelection:keepSelection);
        if(reloadPlayback)ReloadLyricsIfCurrent(key);
        ShowFeedback(feedback,kind);
    }

    private void ReloadLyricsIfCurrent(string? key)
    {
        if(!Owner.Exiting&&Owner.Track is {} track&&(key==null||track.Key==key))_=Owner.LoadLyrics();
    }

    private async Task ClearForRescan(LyricLibraryEntry expected)
    {
        if(OperationInProgress||_editor!=null||expected.Deleted)return;
        LyricLibraryEntry? cleared=null;
        SetBusy(true);
        try
        {
            var explanation=Ui.Text("移除这首歌的歌词和缓存，保留曲目及同步偏移，随后打开版本搜索。",13);
            if(await ShowDialog(Dialog("清空歌词并重搜",explanation,"清空并搜索"))!=ContentDialogResult.Primary)return;
            cleared=await Task.Run(()=>Service.Clear(expected,forRescan:true));
            await RefreshEntries(expected.Key,force:true);
            ShowFeedback("歌词已清空。");
        }
        catch(LyricLibraryConflictException){RefreshAfterConflict("清空歌词");}
        catch(Exception ex){Fail("清空歌词失败",ex);}
        finally{SetBusy(false);}
        if(cleared==null||cleared.Deleted)return;
        await CandidateDialog(cleared,reloadPlayback:false);
        ReloadLyricsIfCurrent(cleared.Key);
    }

    private async Task RestoreDeleted(LyricLibraryEntry expected,bool chooseSource,bool keepSelection=false)
    {
        if(OperationInProgress||_editor!=null||!expected.Deleted)return;
        LyricLibraryEntry? restored=null;
        SetBusy(true);
        try
        {
            var explanation=Ui.Text("让这首歌回到歌词库。先前删除的歌词不会恢复，恢复后可重新选择版本。",13);
            if(await ShowDialog(Dialog("恢复歌词记录",explanation,"恢复记录"))!=ContentDialogResult.Primary)return;
            restored=await Task.Run(()=>Service.Library.Recover(expected));
            if(!keepSelection)ResetFilters(apply:false);
            await RefreshEntries(keepSelection?null:restored.Key,force:true,keepSelection:keepSelection);
            ShowFeedback($"已恢复《{restored.Title}》的歌词记录");
        }
        catch(LyricLibraryConflictException){RefreshAfterConflict("恢复歌词记录");}
        catch(Exception ex){Fail("恢复歌词记录失败",ex);}
        finally{SetBusy(false);}
        if(restored==null)return;
        if(chooseSource)await CandidateDialog(restored,reloadPlayback:false);
        ReloadLyricsIfCurrent(restored.Key);
    }

    private async Task RestoreAutomatic(LyricLibraryEntry expected)
    {
        if(OperationInProgress||_editor!=null||expected.Deleted)return;
        SetBusy(true);
        try
        {
            var hasOffset=TrackLyricTiming.Get(Owner.Prefs.LyricsOffsets,expected.Key)!=0;
            var message="解除歌词锁定和手动选择标记。当前歌词会保留，找到更高分的同一录音才会替换。";
            if(expected.Instrumental)message+="\n同时取消纯音乐标记。";
            if(hasOffset)message+="\n同步偏移仍保留，归零后可自动更新。";
            if(await ShowDialog(Dialog("恢复自动匹配",Ui.Text(message,13),"恢复自动匹配"))!=ContentDialogResult.Primary)return;
            var restored=await Task.Run(()=>Service.Library.RestoreAutomaticMatching(expected));
            await AfterChange(restored.Key,hasOffset?"歌词已解锁。同步偏移归零后可自动更新。":"已恢复自动匹配");
        }
        catch(LyricLibraryConflictException){RefreshAfterConflict("恢复自动匹配");}
        catch(Exception ex){Fail("恢复自动匹配失败",ex);}
        finally{SetBusy(false);}
    }

    private static string BatchNames(IReadOnlyList<LyricLibraryEntry> entries)
    {
        var names=string.Join("、",entries.Take(3).Select(entry=>entry.Title));
        return entries.Count>3?$"{names} 等 {entries.Count} 首":names;
    }

    private async Task Delete(IReadOnlyList<LyricLibraryEntry> entries,bool keepSelection=false)
    {
        if(OperationInProgress||_editor!=null)return;
        entries=entries.Where(entry=>!entry.Deleted).ToArray();
        if(entries.Count==0){ShowFeedback("没有可删除的歌词记录。");return;}
        SetBusy(true);
        try
        {
            var content=Ui.Text($"将《{BatchNames(entries)}》移入「已删除」，并清除 LumiBar 保存的歌词、缓存和同步偏移。播放器里的歌曲会保留。",13);
            var confirmation=Dialog(entries.Count==1?"删除此曲信息？":"删除所选歌曲信息？",content,"删除");
            if(await ShowDialog(confirmation)!=ContentDialogResult.Primary)return;
            var succeeded=new List<LyricLibraryEntry>();
            foreach(var entry in entries)
            {
                try
                {
                    await Task.Run(()=>Service.Clear(entry));
                    succeeded.Add(entry);_checked.Remove(entry.Key);
                }
                catch(Exception ex){App.Log("lyric library delete",ex);}
            }
            foreach(var entry in succeeded)Owner.Prefs.LyricsOffsets.Remove(entry.Key);
            if(succeeded.Count>0)Owner.PersistSettings();
            var failed=entries.Count-succeeded.Count;
            var feedback=succeeded.Count==0?$"删除《{BatchNames(entries)}》失败，请重试。":
                $"已删除《{BatchNames(succeeded)}》的歌词记录";
            if(failed>0&&succeeded.Count>0)feedback+=$" · {failed} 首需要重试";
            await AfterChange(null,feedback,reloadPlayback:Owner.Track is {} track&&succeeded.Any(entry=>entry.Key==track.Key),
                keepSelection:keepSelection,kind:succeeded.Count==0?FeedbackKind.Error:failed>0?FeedbackKind.Warning:FeedbackKind.Notice);
        }
        catch(Exception ex){Fail("删除歌词记录失败",ex);}
        finally{SetBusy(false);}
    }

    private void BuildBatchBar()
    {
        _batchBar.Children.Clear();
        _batchLabel=null;_finishBatch=null;_cancelBatch=null;
        if(!_multiple){_batchBar.Children.Add(ButtonFor("多选",()=>SetMultiple(true)));return;}
        var choices=new Button{Content="批量操作"};
        ConfigureButton(choices,"对已勾选歌曲应用批量操作");
        var menu=new MenuFlyout();
        void Add(string title,Func<Task> action)
        {
            var item=new MenuFlyoutItem{Text=title,FontFamily=Typography.Default};
            item.Click+=async(_,_)=>await RunAction(title,action);
            menu.Items.Add(item);
        }
        Add("全选筛选结果",()=>{foreach(var item in _shown)_checked.Add(item.Key);ApplyFilter();return Task.CompletedTask;});
        Add("清空勾选",()=>{_checked.Clear();ApplyFilter();return Task.CompletedTask;});
        var commonCount=menu.Items.Count;
        Add("恢复勾选记录…",RestoreChecked);
        var restore=menu.Items.Last();
        Add("重新匹配歌词…",BatchMatch);
        Add("导出勾选歌词…",BatchExport);
        Add("标记为纯音乐",()=>BatchInstrumental(true));
        Add("撤销纯音乐标记",()=>BatchInstrumental(false));
        Add("删除勾选歌词…",()=>Delete(CheckedEntries()));
        menu.Opening+=(_,_) =>
        {
            var selected=CheckedEntries();
            var deletedOnly=_filterMode==9&&selected.All(item=>item.Deleted);
            restore.Visibility=_filterMode==9||selected.Any(item=>item.Deleted)?Visibility.Visible:Visibility.Collapsed;
            restore.IsEnabled=selected.Any(item=>item.Deleted);
            foreach(var item in menu.Items.Skip(commonCount+1))item.Visibility=deletedOnly?Visibility.Collapsed:Visibility.Visible;
        };
        choices.Flyout=menu;
        var options=new Grid{ColumnSpacing=5};
        options.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        options.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        options.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        options.Children.Add(choices);
        _finishBatch=ButtonFor("完成",()=>SetMultiple(false));
        Grid.SetColumn(_finishBatch,1);options.Children.Add(_finishBatch);
        _cancelBatch=ButtonFor("停止",()=>{_batch?.Cancel();return Task.CompletedTask;});
        _cancelBatch.Visibility=Visibility.Collapsed;
        Grid.SetColumn(_cancelBatch,1);options.Children.Add(_cancelBatch);
        _batchLabel=Ui.Text("",11,.8);
        _batchLabel.HorizontalAlignment=HorizontalAlignment.Right;
        _batchLabel.VerticalAlignment=VerticalAlignment.Center;
        Grid.SetColumn(_batchLabel,2);options.Children.Add(_batchLabel);
        _batchBar.Children.Add(options);
        UpdateBatchLabel();
    }

    private void ShowBatchStop(bool processing)
    {
        if(_finishBatch!=null)_finishBatch.Visibility=processing?Visibility.Collapsed:Visibility.Visible;
        if(_cancelBatch!=null)_cancelBatch.Visibility=processing?Visibility.Visible:Visibility.Collapsed;
    }

    private void UpdateBatchLabel(){if(_batchLabel!=null)_batchLabel.Text=$"已选 {_checked.Count}";}
    private LyricLibraryEntry[] CheckedEntries()=>_memory.Where(item=>_checked.Contains(item.Key)).ToArray();

    private async Task RestoreChecked()
    {
        if(OperationInProgress||_editor!=null)return;
        var entries=CheckedEntries().Where(item=>item.Deleted).ToArray();
        if(entries.Length==0)return;
        SetBusy(true);
        try
        {
            var explanation=Ui.Text($"将《{BatchNames(entries)}》恢复到曲库，之后可以重新选择歌词版本。",13);
            if(await ShowDialog(Dialog("恢复勾选记录？",explanation,"恢复记录"))!=ContentDialogResult.Primary)return;
            await RunBatch(entries,(entry,_) =>
            {
                Service.Library.Recover(entry);
                return Task.FromResult(BatchOutcome.Saved);
            },"已恢复");
        }
        catch(Exception ex){Fail("恢复歌词记录失败",ex);}
        finally{SetBusy(false);}
    }

    private async Task SetMultiple(bool enabled)
    {
        if(!await ConfirmDiscard())return;
        if(!enabled){ExitMultiple();return;}
        EndEditor();_multiple=true;_checked.Clear();
        _ignoreSelection=true;
        try{_songs.SelectionMode=ListViewSelectionMode.Multiple;}
        finally{_ignoreSelection=false;}
        BuildBatchBar();ApplyFilter();RenderDetail();
        FlushPendingRefresh();
    }

    private async Task BatchExport()
    {
        if(OperationInProgress||_editor!=null)return;
        var selected=CheckedEntries();
        var entries=selected.Where(entry=>entry.HasLyrics).ToArray();
        if(entries.Length==0){ShowFeedback("所选歌曲没有可导出的歌词。");return;}
        SetBusy(true);
        using var cancellation=new CancellationTokenSource();
        try
        {
            var picker=new FolderPicker{SuggestedStartLocation=PickerLocationId.DocumentsLibrary};
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            var folder=await picker.PickSingleFolderAsync();
            if(folder==null)return;
            _batch=cancellation;
            ShowBatchStop(true);
            var saved=0;
            var failed=0;
            foreach(var entry in entries)
            {
                if(cancellation.IsCancellationRequested)break;
                ShowFeedback($"正在导出 {saved+failed+1} / {entries.Length}",FeedbackKind.Progress);
                StorageFile? file=null;
                try
                {
                    var synced=entry.Lines!.Any(line=>double.IsFinite(line.Seconds));
                    var ttml=synced&&(entry.HasWords||entry.HasTranslation);
                    var extension=ttml?".ttml":synced?".lrc":".txt";
                    var content=LyricDocument.Export(entry.Lines!,ttml);
                    var name=SafeFileName(string.IsNullOrWhiteSpace(entry.Artist)?entry.Title:$"{entry.Title} - {entry.Artist}");
                    file=await folder.CreateFileAsync(name+extension,CreationCollisionOption.GenerateUniqueName);
                    await FileIO.WriteTextAsync(file,content);
                    saved++;
                }
                catch(Exception ex)
                {
                    failed++;
                    App.Log("lyric library batch export",ex);
                    if(file!=null)
                        try{await file.DeleteAsync();}catch(Exception cleanup){App.Log("lyric library batch export cleanup",cleanup);}
                }
            }
            var report=$"已导出 {saved} 首";
            if(failed>0)report+=$" · {failed} 首导出失败";
            if(selected.Length>entries.Length)report+=$" · {selected.Length-entries.Length} 首无歌词";
            if(cancellation.IsCancellationRequested)report+=" · 已停止";
            ShowFeedback(report,failed==0?FeedbackKind.Notice:saved==0?FeedbackKind.Error:FeedbackKind.Warning);
        }
        catch(Exception ex){Fail("批量导出失败",ex);}
        finally
        {
            _batch=null;
            ShowBatchStop(false);
            SetBusy(false);
        }
    }

    private async Task BatchInstrumental(bool value)
    {
        if(OperationInProgress||_editor!=null)return;
        var entries=CheckedEntries().Where(item=>!item.Deleted&&item.Instrumental!=value).ToArray();
        if(entries.Length==0){ShowFeedback(value?"所选歌曲已是纯音乐，或没有勾选可更改的歌曲。":"所选歌曲中没有纯音乐标记。");return;}
        SetBusy(true);
        try
        {
            var title=value?"标记为纯音乐":"撤销纯音乐标记";
            var description=value?"保留原歌词，播放时隐藏歌词并暂停自动匹配。":"恢复原来的歌词显示和匹配设定。";
            if(await ShowDialog(Dialog(title,Ui.Text($"{description}\n{BatchNames(entries)}",13),title))!=ContentDialogResult.Primary)return;
            await RunBatch(entries,(entry,_)=>
            {
                Service.Library.Replace(entry,entry with{Instrumental=value});
                return Task.FromResult(BatchOutcome.Saved);
            });
        }
        catch(Exception ex){Fail("批量修改纯音乐标记失败",ex);}
        finally{SetBusy(false);}
    }

    private async Task BatchMatch()
    {
        if(OperationInProgress||_editor!=null)return;
        var checkedEntries=CheckedEntries().Where(item=>!item.Deleted&&!item.Instrumental).ToArray();
        if(checkedEntries.Length==0){ShowFeedback("请先勾选可重新匹配的歌曲。");return;}
        SetBusy(true);
        try
        {
            var content=Ui.Stack(8);var include=new CheckBox{Content="纳入已锁定或调过同步的歌曲"};
            var online=new CheckBox{Content="向在线歌词来源查询歌曲信息",IsChecked=true};
            var unlock=new CheckBox{Content="替换成功后解除歌词锁定",IsEnabled=false};
            var count=Ui.Text("",13);
            bool Protected(LyricLibraryEntry entry)=>entry.IsAdjusted(TrackLyricTiming.Get(Owner.Prefs.LyricsOffsets,entry.Key));
            LyricLibraryEntry[] Selected()=>checkedEntries.Where(entry=>include.IsChecked==true||!Protected(entry)).ToArray();
            var dialog=Dialog("批量匹配歌词",content,"开始匹配");
            void Update()
            {
                var found=Selected().Length;
                count.Text=$"将检查 {found} 首歌。找到同一录音的同步歌词后才替换。";
                dialog.IsPrimaryButtonEnabled=found>0;
                unlock.IsEnabled=include.IsChecked==true&&checkedEntries.Any(entry=>entry.Locked);
                if(!unlock.IsEnabled)unlock.IsChecked=false;
            }
            include.Checked+=(_,_)=>Update();include.Unchecked+=(_,_)=>Update();
            content.Children.Add(count);content.Children.Add(include);content.Children.Add(unlock);content.Children.Add(online);Update();
            if(await ShowDialog(dialog)!=ContentDialogResult.Primary)return;
            var useOnline=online.IsChecked==true;
            var releaseLock=unlock.IsChecked==true;
            var allowWords=Owner.Prefs.AutoWordLyrics;
            await RunBatch(Selected(),async(entry,token)=>
            {
                var (items,partialFailure)=await Service.SearchCandidates(entry,"",useOnline,token,exactRecording:true);
                var best=entry.HasLyrics?LyricMatchScore.PickCachedUpgrade(entry,items,allowWords,review:true)
                    :LyricMatchScore.PickAutomatic(entry,items,allowWords);
                token.ThrowIfCancellationRequested();
                if(best==null)
                {
                    if(partialFailure)return BatchOutcome.Retry;
                    return entry.HasLyrics?BatchOutcome.Retained:BatchOutcome.NotFound;
                }
                best=LyricsService.ApplyWordPreference(best,allowWords);
                Service.Library.Replace(entry,entry with{Lines=best.Lines,Source=LyricsService.LyricStatus(best),ManualSource=false,
                    Locked=entry.Locked&&!releaseLock,AutomaticMatchRevision=LyricMatchScore.AutomaticMatchRevision});
                return BatchOutcome.Saved;
            });
        }
        catch(Exception ex){Fail("批量匹配歌词失败",ex);}
        finally{SetBusy(false);}
    }

    private enum BatchOutcome{Saved,Retained,NotFound,Retry}

    private async Task RunBatch(IReadOnlyList<LyricLibraryEntry> entries,Func<LyricLibraryEntry,CancellationToken,Task<BatchOutcome>> apply,
        string savedLabel="已保存")
    {
        if(entries.Count==0)return;
        using var cancellation=new CancellationTokenSource();_batch=cancellation;
        ShowBatchStop(true);
        var processed=0;var saved=0;var retained=0;var notFound=0;var reloadPlayback=false;
        try
        {
            foreach(var entry in entries)
            {
                if(cancellation.IsCancellationRequested)break;
                ShowFeedback($"已处理 {processed} / {entries.Count} · {savedLabel} {saved}",FeedbackKind.Progress);
                try
                {
                    var outcome=await Task.Run(()=>apply(entry,cancellation.Token),cancellation.Token);
                    if(outcome!=BatchOutcome.Retry)_checked.Remove(entry.Key);
                    switch(outcome)
                    {
                        case BatchOutcome.Saved:saved++;reloadPlayback|=Owner.Track?.Key==entry.Key;break;
                        case BatchOutcome.Retained:retained++;break;
                        case BatchOutcome.NotFound:notFound++;break;
                    }
                }
                catch(OperationCanceledException) when(cancellation.IsCancellationRequested){break;}
                catch(Exception ex){App.Log("lyric library batch",ex);}
                processed++;
            }
            var retry=processed-saved-retained-notFound;
            var pending=entries.Count-processed;
            var summary=new List<string>{$"{savedLabel} {saved} 首"};
            if(retained>0)summary.Add($"保留现有歌词 {retained} 首");
            if(notFound>0)summary.Add($"未找到匹配 {notFound} 首");
            if(retry>0)summary.Add($"{retry} 首仍勾选，可重试");
            if(pending>0)summary.Add($"{pending} 首尚未处理");
            await AfterChange(null,string.Join(" · ",summary),reloadPlayback:reloadPlayback,keepSelection:true,
                kind:retry>0?FeedbackKind.Warning:FeedbackKind.Notice);
        }
        finally
        {
            ShowBatchStop(false);
            _batch=null;
        }
    }
}
