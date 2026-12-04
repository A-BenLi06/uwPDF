using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace LitePdfViewer
{
    internal sealed class DocumentTabsHost : Grid
    {
        private sealed class DocumentTab
        {
            public MainPage Reader;
            public StorageFile File;
            public StackPanel Header;
            public ToggleButton SwitchButton;
        }

        private readonly List<DocumentTab> tabs = new List<DocumentTab>();
        private readonly SemaphoreSlim sessionChanges = new SemaphoreSlim(1, 1);
        private readonly ContentControl readerArea = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        private readonly StackPanel strip = new StackPanel { Orientation = Orientation.Horizontal };
        private DocumentTab activeTab;

        internal DocumentTabsHost()
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var rail = new ScrollViewer
            {
                Content = strip,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                ZoomMode = ZoomMode.Disabled,
                Margin = new Thickness(9, 4, 9, 0)
            };
            AutomationProperties.SetName(rail, L.Get("DocumentTabs"));
            Children.Add(rail);
            Grid.SetRow(readerArea, 1);
            Children.Add(readerArea);
            SelectTab(AddTab(null));
        }

        internal MainPage ActiveReader { get { return activeTab.Reader; } }

        internal async Task OpenAsync(StorageFile file)
        {
            await sessionChanges.WaitAsync();
            try
            {
                foreach (var tab in tabs)
                    if (tab.File != null && tab.File.IsEqual(file))
                    {
                        SelectTab(tab);
                        return;
                    }

                var destination = activeTab.File == null ? activeTab : AddTab(file);
                destination.File = file;
                UpdateHeader(destination);
                SelectTab(destination);
                await destination.Reader.LoadTabDocumentAsync(file);
            }
            finally { sessionChanges.Release(); }
        }

        internal async Task FlushDraftsAsync()
        {
            var snapshot = tabs.ToArray();
            foreach (var tab in snapshot)
            {
                tab.Reader.ReleaseRetiredRenderSurfaces();
                await tab.Reader.FlushDraftAsync();
            }
        }

        private DocumentTab AddTab(StorageFile file)
        {
            var tab = new DocumentTab
            {
                File = file,
                Reader = new MainPage { OpenInDocumentTab = OpenAsync, TabAllowsWindowResize = tabs.Count == 0 },
                Header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 6, 4) },
                SwitchButton = new ToggleButton { MaxWidth = 220, MinHeight = 32 }
            };
            tab.Reader.TabDirtyChanged += (sender, args) => UpdateHeader(tab);
            tab.SwitchButton.Click += (sender, args) =>
            {
                SelectTab(tab);
                tab.SwitchButton.IsChecked = true;
            };
            var close = new Button
            {
                Content = new FontIcon { FontFamily = new Windows.UI.Xaml.Media.FontFamily("Segoe MDL2 Assets"), Glyph = "\uE711", FontSize = 10 },
                MinWidth = 32,
                MinHeight = 32
            };
            AutomationProperties.SetName(close, L.Get("CloseDocumentTab"));
            ToolTipService.SetToolTip(close, L.Get("CloseDocumentTab"));
            close.Click += async (s, e) => await CloseAsync(tab);
            tab.Header.Children.Add(tab.SwitchButton);
            tab.Header.Children.Add(close);
            tabs.Add(tab);
            strip.Children.Add(tab.Header);
            UpdateHeader(tab);
            return tab;
        }

        private static void UpdateHeader(DocumentTab tab)
        {
            var title = tab.File == null ? L.Get("EmptyDocumentTab") : tab.File.Name;
            tab.SwitchButton.Content = new TextBlock
            {
                Text = tab.Reader.TabHasUnsavedChanges ? "* " + title : title,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            ToolTipService.SetToolTip(tab.SwitchButton, title);
        }

        private void SelectTab(DocumentTab tab)
        {
            if (activeTab == tab) return;
            if (activeTab != null)
            {
                activeTab.Reader.SuspendDocumentTab();
                activeTab.SwitchButton.IsChecked = false;
                readerArea.Content = null;
            }
            activeTab = tab;
            tab.SwitchButton.IsChecked = true;
            readerArea.Content = tab.Reader;
            tab.Reader.ResumeDocumentTab();
        }

        private async Task CloseAsync(DocumentTab tab)
        {
            await sessionChanges.WaitAsync();
            try
            {
                var index = tabs.IndexOf(tab);
                if (index < 0 || (tabs.Count == 1 && tab.File == null)) return;
                if (tab.Reader.TabHasUnsavedChanges) SelectTab(tab);
                if (!await tab.Reader.CloseDocumentTabAsync()) return;

                if (activeTab == tab)
                {
                    readerArea.Content = null;
                    activeTab = null;
                }
                tabs.RemoveAt(index);
                strip.Children.Remove(tab.Header);
                if (activeTab == null)
                    SelectTab(tabs.Count == 0 ? AddTab(null) : tabs[Math.Min(index, tabs.Count - 1)]);
            }
            finally { sessionChanges.Release(); }
        }
    }
}