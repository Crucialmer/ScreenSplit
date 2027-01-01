using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using WinMan;

namespace FancyWM.Tests.Utilities
{
    [TestClass]
    public class ManualResizeSnapStateTest
    {
        private static readonly Rectangle WorkArea = Rectangle.OffsetAndSize(0, 0, 1920, 1040);

        [TestMethod]
        public void SnappedWindowWithoutManualResizeIsTreatedAsSnappedOnDragStart()
        {
            var hwnd = new IntPtr(0x00510001);
            var preSnap = Rectangle.OffsetAndSize(200, 150, 900, 650);
            var leftHalf = Rectangle.OffsetAndSize(0, 0, 960, 1040);
            try
            {
                TilingService.MarkSnappedForTest(hwnd, preSnap);

                bool isSnapped = TilingService.ShouldTreatAsSnappedOnDragStart(
                    hwnd,
                    leftHalf,
                    WorkArea,
                    isMaximized: false,
                    isInstanceSnapped: true);

                Assert.IsTrue(isSnapped);
            }
            finally
            {
                TilingService.ClearAllStaticSnapStateForTest(hwnd);
            }
        }

        [TestMethod]
        public void ManualResizeClearsSnapStateAndPreventsRevertOnSubsequentDrag()
        {
            var hwnd = new IntPtr(0x00510002);
            var preSnap = Rectangle.OffsetAndSize(200, 150, 900, 650);
            var nearLeftHalf = Rectangle.OffsetAndSize(0, 0, 980, 1030);
            var nearFullWorkArea = Rectangle.OffsetAndSize(5, 5, 1910, 1030);
            try
            {
                TilingService.MarkSnappedForTest(hwnd, preSnap);
                TilingService.ClearGlobalSnapStateForManualResize(hwnd, nearLeftHalf);

                Assert.IsFalse(TilingService.ShouldTreatAsSnappedOnDragStart(
                    hwnd,
                    nearLeftHalf,
                    WorkArea,
                    isMaximized: false,
                    isInstanceSnapped: true));

                Assert.IsFalse(TilingService.ShouldTreatAsSnappedOnDragStart(
                    hwnd,
                    nearFullWorkArea,
                    WorkArea,
                    isMaximized: false,
                    isInstanceSnapped: true));
            }
            finally
            {
                TilingService.ClearAllStaticSnapStateForTest(hwnd);
            }
        }

        [TestMethod]
        public void BorderClickWithoutSizeChangeDoesNotCountAsManualResize()
        {
            var initial = Rectangle.OffsetAndSize(0, 0, 960, 1040);
            var movedOnly = Rectangle.OffsetAndSize(12, 8, 960, 1040);
            var onePixelJitter = Rectangle.OffsetAndSize(0, 0, 961, 1039);
            var resizedWidth = Rectangle.OffsetAndSize(0, 0, 962, 1040);
            var resizedHeight = Rectangle.OffsetAndSize(0, 0, 960, 1038);

            Assert.IsFalse(TilingService.HasManualResizeSizeChange(initial, movedOnly));
            Assert.IsFalse(TilingService.HasManualResizeSizeChange(initial, onePixelJitter));
            Assert.IsTrue(TilingService.HasManualResizeSizeChange(initial, resizedWidth));
            Assert.IsTrue(TilingService.HasManualResizeSizeChange(initial, resizedHeight));
        }

        [TestMethod]
        public void MaximizedWindowStillTreatedAsSnappedEvenAfterManualResize()
        {
            var hwnd = new IntPtr(0x00510003);
            var manualRect = Rectangle.OffsetAndSize(100, 100, 1200, 800);
            try
            {
                TilingService.ClearGlobalSnapStateForManualResize(hwnd, manualRect);

                Assert.IsTrue(TilingService.ShouldTreatAsSnappedOnDragStart(
                    hwnd,
                    WorkArea,
                    WorkArea,
                    isMaximized: true,
                    isInstanceSnapped: false));
            }
            finally
            {
                TilingService.ClearAllStaticSnapStateForTest(hwnd);
            }
        }

        [TestMethod]
        public void ResnappingAfterManualResizeReenablesUnsnapRestore()
        {
            var hwnd = new IntPtr(0x00510004);
            var manualRect = Rectangle.OffsetAndSize(150, 120, 1100, 720);
            var rightHalf = Rectangle.OffsetAndSize(960, 0, 960, 1040);
            try
            {
                TilingService.ClearGlobalSnapStateForManualResize(hwnd, manualRect);
                Assert.IsFalse(TilingService.ShouldTreatAsSnappedOnDragStart(
                    hwnd,
                    manualRect,
                    WorkArea,
                    isMaximized: false,
                    isInstanceSnapped: false));

                TilingService.MarkSnappedForTest(hwnd, manualRect);
                Assert.IsTrue(TilingService.ShouldTreatAsSnappedOnDragStart(
                    hwnd,
                    rightHalf,
                    WorkArea,
                    isMaximized: false,
                    isInstanceSnapped: true));
            }
            finally
            {
                TilingService.ClearAllStaticSnapStateForTest(hwnd);
            }
        }
    }
}
