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

        private double m_overlayUiScale = 1.0;
        public double OverlayUiScale { get => m_overlayUiScale; set => SetField(ref m_overlayUiScale, value); }

        private CornerRadius m_previewBorderCornerRadius = new(18);
        public CornerRadius PreviewBorderCornerRadius { get => m_previewBorderCornerRadius; set => SetField(ref m_previewBorderCornerRadius, value); }

        private CornerRadius m_previewBorderInnerCornerRadius = new(16.5);
        public CornerRadius PreviewBorderInnerCornerRadius { get => m_previewBorderInnerCornerRadius; set => SetField(ref m_previewBorderInnerCornerRadius, value); }

        private Thickness m_previewBorderThickness = new(1.5);
        public Thickness PreviewBorderThickness { get => m_previewBorderThickness; set => SetField(ref m_previewBorderThickness, value); }

        private CornerRadius m_previewPillCornerRadius = new(20);
        public CornerRadius PreviewPillCornerRadius { get => m_previewPillCornerRadius; set => SetField(ref m_previewPillCornerRadius, value); }

        private Thickness m_previewPillPadding = new(18, 9, 18, 9);
        public Thickness PreviewPillPadding { get => m_previewPillPadding; set => SetField(ref m_previewPillPadding, value); }

        private double m_previewPillIconBoxSize = 24;
        public double PreviewPillIconBoxSize { get => m_previewPillIconBoxSize; set => SetField(ref m_previewPillIconBoxSize, value); }

        private CornerRadius m_previewPillIconCornerRadius = new(12);
        public CornerRadius PreviewPillIconCornerRadius { get => m_previewPillIconCornerRadius; set => SetField(ref m_previewPillIconCornerRadius, value); }

        private Thickness m_previewPillIconMargin = new(0, 0, 9, 0);
        public Thickness PreviewPillIconMargin { get => m_previewPillIconMargin; set => SetField(ref m_previewPillIconMargin, value); }

        private double m_previewPillIconFontSize = 12;
        public double PreviewPillIconFontSize { get => m_previewPillIconFontSize; set => SetField(ref m_previewPillIconFontSize, value); }

        private double m_previewPillFontSize = 14;
        public double PreviewPillFontSize { get => m_previewPillFontSize; set => SetField(ref m_previewPillFontSize, value); }

        private double m_splitDividerBarThickness = 4;
        public double SplitDividerBarThickness { get => m_splitDividerBarThickness; set => SetField(ref m_splitDividerBarThickness, value); }

        private CornerRadius m_splitDividerBarCornerRadius = new(2);
        public CornerRadius SplitDividerBarCornerRadius { get => m_splitDividerBarCornerRadius; set => SetField(ref m_splitDividerBarCornerRadius, value); }

        private double m_splitDividerCoreThickness = 1.5;
        public double SplitDividerCoreThickness { get => m_splitDividerCoreThickness; set => SetField(ref m_splitDividerCoreThickness, value); }

        private CornerRadius m_splitDividerPillCornerRadius = new(14);
        public CornerRadius SplitDividerPillCornerRadius { get => m_splitDividerPillCornerRadius; set => SetField(ref m_splitDividerPillCornerRadius, value); }

        private Thickness m_splitDividerPillPadding = new(11, 5.5, 11, 5.5);
        public Thickness SplitDividerPillPadding { get => m_splitDividerPillPadding; set => SetField(ref m_splitDividerPillPadding, value); }

        private double m_splitDividerDotSize = 8;
        public double SplitDividerDotSize { get => m_splitDividerDotSize; set => SetField(ref m_splitDividerDotSize, value); }

        private CornerRadius m_splitDividerDotCornerRadius = new(4);
        public CornerRadius SplitDividerDotCornerRadius { get => m_splitDividerDotCornerRadius; set => SetField(ref m_splitDividerDotCornerRadius, value); }

        private Thickness m_splitDividerDotMargin = new(0, 0, 6.5, 0);
        public Thickness SplitDividerDotMargin { get => m_splitDividerDotMargin; set => SetField(ref m_splitDividerDotMargin, value); }

        private double m_splitDividerFontSize = 12;
        public double SplitDividerFontSize { get => m_splitDividerFontSize; set => SetField(ref m_splitDividerFontSize, value); }

        internal void ApplyOverlayUiScale(double scale)
        {
            double s = System.Math.Clamp(scale > 0 ? scale : 1.0, 0.85, 3.5);
            OverlayUiScale = s;

            PreviewBorderCornerRadius = new CornerRadius(18 * s);
            PreviewBorderInnerCornerRadius = new CornerRadius(16.5 * s);
            PreviewBorderThickness = new Thickness(System.Math.Max(1.0, 1.5 * s));
            PreviewPillCornerRadius = new CornerRadius(20 * s);
            PreviewPillPadding = new Thickness(18 * s, 9 * s, 18 * s, 9 * s);
            double iconBox = System.Math.Round(24 * s);
            PreviewPillIconBoxSize = iconBox;
            PreviewPillIconCornerRadius = new CornerRadius(iconBox / 2.0);
            PreviewPillIconMargin = new Thickness(0, 0, 9 * s, 0);
            PreviewPillIconFontSize = System.Math.Round(12 * s, 1);
            PreviewPillFontSize = System.Math.Round(14 * s, 1);

            double barThickness = System.Math.Max(3.0, System.Math.Round(4 * s, 1));
            SplitDividerBarThickness = barThickness;
            SplitDividerBarCornerRadius = new CornerRadius(barThickness / 2.0);
            SplitDividerCoreThickness = System.Math.Max(1.0, System.Math.Round(1.5 * s, 1));
            SplitDividerPillCornerRadius = new CornerRadius(14 * s);
            SplitDividerPillPadding = new Thickness(11 * s, 5.5 * s, 11 * s, 5.5 * s);
            double dotSize = System.Math.Round(8 * s);
            SplitDividerDotSize = dotSize;
            SplitDividerDotCornerRadius = new CornerRadius(dotSize / 2.0);
            SplitDividerDotMargin = new Thickness(0, 0, 6.5 * s, 0);
            SplitDividerFontSize = System.Math.Round(12 * s, 1);
        }
    }
}
