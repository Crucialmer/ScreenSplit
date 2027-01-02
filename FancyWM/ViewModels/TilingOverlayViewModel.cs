using System.Collections.ObjectModel;
using System.Windows;

using WinMan;

namespace FancyWM.ViewModels
{
    public class TilingOverlayViewModel : ViewModelBase
    {
        private Visibility m_overlayVisibility;
        private ObservableCollection<TilingPanelViewModel> m_panelElements = [];
        private ObservableCollection<TilingWindowViewModel> m_windowElements = [];
        private Rectangle m_focusRectangle;
        private Rectangle m_previewRectangle;
        private Rectangle m_splitDividerRectangle;
        private double m_displayScaling;
        private double m_fontSize;
        private double m_iconSize;
        private double m_tabWidth;

        public double DisplayScaling { get => m_displayScaling; set => SetField(ref m_displayScaling, value); }
        public double FontSize { get => m_fontSize; set => SetField(ref m_fontSize, value); }
        public double IconSize { get => m_iconSize; set => SetField(ref m_iconSize, value); }
        public double TabWidth { get => m_tabWidth; set => SetField(ref m_tabWidth, value); }

        public Visibility OverlayVisibility { get => m_overlayVisibility; set => SetField(ref m_overlayVisibility, value); }

        public ObservableCollection<TilingPanelViewModel> PanelElements { get => m_panelElements; set => SetField(ref m_panelElements, value); }

        public ObservableCollection<TilingWindowViewModel> WindowElements { get => m_windowElements; set => SetField(ref m_windowElements, value); }

        public Rectangle FocusRectangle { get => m_focusRectangle; set => SetField(ref m_focusRectangle, value); }

        [DerivedProperty(nameof(FocusRectangle))]
        public bool IsFocusRectangleVisible => m_focusRectangle.Width != 0;

        private Visibility m_previewVisibility = Visibility.Collapsed;
        public Visibility PreviewVisibility { get => m_previewVisibility; set => SetField(ref m_previewVisibility, value); }

        public Rectangle PreviewRectangle
        {
            get => m_previewRectangle;
            set
            {
                SetField(ref m_previewRectangle, value);
                PreviewVisibility = (value.Width > 0 && value.Height > 0) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        [DerivedProperty(nameof(PreviewRectangle))]
        public bool IsPreviewRectangleVisible => m_previewRectangle.Width != 0;

        private Visibility m_previewTitleVisibility = Visibility.Collapsed;
        public Visibility PreviewTitleVisibility { get => m_previewTitleVisibility; set => SetField(ref m_previewTitleVisibility, value); }

        private string? m_previewTitle;
        public string? PreviewTitle
        {
            get => m_previewTitle;
            set
            {
                SetField(ref m_previewTitle, value);
                PreviewTitleVisibility = !string.IsNullOrEmpty(value) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private Visibility m_splitDividerVisibility = Visibility.Collapsed;
        public Visibility SplitDividerVisibility { get => m_splitDividerVisibility; set => SetField(ref m_splitDividerVisibility, value); }

        public Rectangle SplitDividerRectangle
        {
            get => m_splitDividerRectangle;
            set
            {
                SetField(ref m_splitDividerRectangle, value);
                SplitDividerVisibility = (value.Width > 0 && value.Height > 0) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private bool m_isSplitDividerVertical = true;
        public bool IsSplitDividerVertical { get => m_isSplitDividerVertical; set => SetField(ref m_isSplitDividerVertical, value); }

        private Visibility m_splitDividerLabelVisibility = Visibility.Collapsed;
        public Visibility SplitDividerLabelVisibility { get => m_splitDividerLabelVisibility; set => SetField(ref m_splitDividerLabelVisibility, value); }

        private string? m_splitDividerLabel;
        public string? SplitDividerLabel
        {
            get => m_splitDividerLabel;
            set
            {
                SetField(ref m_splitDividerLabel, value);
                SplitDividerLabelVisibility = !string.IsNullOrEmpty(value) ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }
}
