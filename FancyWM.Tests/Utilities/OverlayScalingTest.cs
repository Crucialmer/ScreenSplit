using System.Windows;

using FancyWM.ViewModels;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FancyWM.Tests.Utilities
{
    [TestClass]
    public class OverlayScalingTest
    {
        [TestMethod]
        public void ComputeOverlayUiScaleAdaptsAcrossResolutionsAndDpi()
        {
            Assert.AreEqual(1.0, TilingOverlayRenderer.ComputeOverlayUiScale(1.0, 1920, 1080), 0.001);
            Assert.AreEqual(1.25, TilingOverlayRenderer.ComputeOverlayUiScale(1.25, 1920, 1080), 0.001);
            Assert.AreEqual(1.0 + ((1440.0 / 1080.0 - 1.0) * 0.5), TilingOverlayRenderer.ComputeOverlayUiScale(1.0, 2560, 1440), 0.001);
            Assert.AreEqual(1.5, TilingOverlayRenderer.ComputeOverlayUiScale(1.5, 2560, 1440), 0.001);
            Assert.AreEqual(1.5, TilingOverlayRenderer.ComputeOverlayUiScale(1.0, 3840, 2160), 0.001);
            Assert.AreEqual(1.5, TilingOverlayRenderer.ComputeOverlayUiScale(1.5, 3840, 2160), 0.001);
            Assert.AreEqual(2.0, TilingOverlayRenderer.ComputeOverlayUiScale(2.0, 3840, 2160), 0.001);
            Assert.AreEqual(1.5, TilingOverlayRenderer.ComputeOverlayUiScale(1.5, 2160, 3840), 0.001);
            Assert.AreEqual(1.0, TilingOverlayRenderer.ComputeOverlayUiScale(1.0, 1366, 768), 0.001);
            Assert.AreEqual(3.5, TilingOverlayRenderer.ComputeOverlayUiScale(5.0, 7680, 4320), 0.001);
            Assert.AreEqual(1.0, TilingOverlayRenderer.ComputeOverlayUiScale(0.0, 1920, 1080), 0.001);
        }

        [TestMethod]
        public void ViewModelApplyOverlayUiScaleScalesFontsAndMetricsProportionally()
        {
            var vm = new TilingOverlayViewModel();
            vm.ApplyOverlayUiScale(2.0);

            Assert.AreEqual(2.0, vm.OverlayUiScale, 0.001);
            Assert.AreEqual(28.0, vm.PreviewPillFontSize, 0.001);
            Assert.AreEqual(24.0, vm.PreviewPillIconFontSize, 0.001);
            Assert.AreEqual(48.0, vm.PreviewPillIconBoxSize, 0.001);
            Assert.AreEqual(new Thickness(36, 18, 36, 18), vm.PreviewPillPadding);
            Assert.AreEqual(new CornerRadius(36), vm.PreviewBorderCornerRadius);
            Assert.AreEqual(new CornerRadius(33), vm.PreviewBorderInnerCornerRadius);
            Assert.AreEqual(new Thickness(3.0), vm.PreviewBorderThickness);

            Assert.AreEqual(24.0, vm.SplitDividerFontSize, 0.001);
            Assert.AreEqual(8.0, vm.SplitDividerBarThickness, 0.001);
            Assert.AreEqual(new CornerRadius(4.0), vm.SplitDividerBarCornerRadius);
            Assert.AreEqual(3.0, vm.SplitDividerCoreThickness, 0.001);
            Assert.AreEqual(new Thickness(22, 11, 22, 11), vm.SplitDividerPillPadding);
            Assert.AreEqual(16.0, vm.SplitDividerDotSize, 0.001);
        }
    }
}
