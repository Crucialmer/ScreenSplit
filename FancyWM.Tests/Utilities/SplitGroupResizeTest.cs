using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using WinMan;

namespace FancyWM.Tests.Utilities
{
    [TestClass]
    public class SplitGroupResizeTest
    {
        private static readonly Rectangle WorkArea = Rectangle.OffsetAndSize(0, 0, 1920, 1040);

        [TestMethod]
        public void DetectResizeEdgeFromHitTestMapsSingleEdgesAndIgnoresCorners()
        {
            Assert.AreEqual(TilingService.SplitResizeEdge.Left, TilingService.DetectResizeEdgeFromHitTest(10));
            Assert.AreEqual(TilingService.SplitResizeEdge.Right, TilingService.DetectResizeEdgeFromHitTest(11));
            Assert.AreEqual(TilingService.SplitResizeEdge.Top, TilingService.DetectResizeEdgeFromHitTest(12));
            Assert.AreEqual(TilingService.SplitResizeEdge.Bottom, TilingService.DetectResizeEdgeFromHitTest(15));

            // Corners and non-resize hit tests must return None
            Assert.AreEqual(TilingService.SplitResizeEdge.None, TilingService.DetectResizeEdgeFromHitTest(13)); // HTTOPLEFT
            Assert.AreEqual(TilingService.SplitResizeEdge.None, TilingService.DetectResizeEdgeFromHitTest(14)); // HTTOPRIGHT
            Assert.AreEqual(TilingService.SplitResizeEdge.None, TilingService.DetectResizeEdgeFromHitTest(16)); // HTBOTTOMLEFT
            Assert.AreEqual(TilingService.SplitResizeEdge.None, TilingService.DetectResizeEdgeFromHitTest(17)); // HTBOTTOMRIGHT
            Assert.AreEqual(TilingService.SplitResizeEdge.None, TilingService.DetectResizeEdgeFromHitTest(2));  // HTCAPTION
        }

        [TestMethod]
        public void DetectResizeEdgeFromGeometryDetectsSingleSideOnly()
        {
            var initial = Rectangle.OffsetAndSize(0, 0, 960, 1040);

            Assert.AreEqual(
                TilingService.SplitResizeEdge.Right,
                TilingService.DetectResizeEdgeFromGeometry(initial, new Rectangle(0, 0, 1020, 1040)));
            Assert.AreEqual(
                TilingService.SplitResizeEdge.Left,
                TilingService.DetectResizeEdgeFromGeometry(initial, new Rectangle(40, 0, 960, 1040)));
            Assert.AreEqual(
                TilingService.SplitResizeEdge.Bottom,
                TilingService.DetectResizeEdgeFromGeometry(initial, new Rectangle(0, 0, 960, 980)));
            Assert.AreEqual(
                TilingService.SplitResizeEdge.Top,
                TilingService.DetectResizeEdgeFromGeometry(initial, new Rectangle(0, 50, 960, 1040)));

            // Corner resize or whole-window move returns None
            Assert.AreEqual(
                TilingService.SplitResizeEdge.None,
                TilingService.DetectResizeEdgeFromGeometry(initial, new Rectangle(0, 0, 1020, 980)));
            Assert.AreEqual(
                TilingService.SplitResizeEdge.None,
                TilingService.DetectResizeEdgeFromGeometry(initial, Rectangle.OffsetAndSize(20, 10, 960, 1040)));
        }

        [TestMethod]
        public void FindAdjacentSplitPartnersMatchesLeftRightAndTopBottomSplits()
        {
            var left = Rectangle.OffsetAndSize(0, 0, 960, 1040);
            var right = Rectangle.OffsetAndSize(960, 0, 960, 1040);
            var hA = new IntPtr(0x00610001);
            var hB = new IntPtr(0x00610002);

            var rightPartners = TilingService.FindAdjacentSplitPartners(
                left,
                TilingService.SplitResizeEdge.Right,
                [new(hB, right)],
                scale: 1.0);
            CollectionAssert.AreEqual(new[] { hB }, rightPartners.Select(x => x.Handle).ToArray());

            var leftPartners = TilingService.FindAdjacentSplitPartners(
                right,
                TilingService.SplitResizeEdge.Left,
                [new(hA, left)],
                scale: 1.0);
            CollectionAssert.AreEqual(new[] { hA }, leftPartners.Select(x => x.Handle).ToArray());

            var top = Rectangle.OffsetAndSize(0, 0, 1920, 520);
            var bottom = Rectangle.OffsetAndSize(0, 520, 1920, 520);

            var bottomPartners = TilingService.FindAdjacentSplitPartners(
                top,
                TilingService.SplitResizeEdge.Bottom,
                [new(hB, bottom)],
                scale: 1.0);
            CollectionAssert.AreEqual(new[] { hB }, bottomPartners.Select(x => x.Handle).ToArray());

            var topPartners = TilingService.FindAdjacentSplitPartners(
                bottom,
                TilingService.SplitResizeEdge.Top,
                [new(hA, top)],
                scale: 1.0);
            CollectionAssert.AreEqual(new[] { hA }, topPartners.Select(x => x.Handle).ToArray());
        }

        [TestMethod]
        public void FindAdjacentSplitPartnersGroupsTwoQuartersNextToHalfWindow()
        {
            var leftHalf = Rectangle.OffsetAndSize(0, 0, 960, 1040);
            var topRight = Rectangle.OffsetAndSize(960, 0, 960, 520);
            var bottomRight = Rectangle.OffsetAndSize(960, 520, 960, 520);
            var hTR = new IntPtr(0x00610011);
            var hBR = new IntPtr(0x00610012);

            var partners = TilingService.FindAdjacentSplitPartners(
                leftHalf,
                TilingService.SplitResizeEdge.Right,
                [new(hTR, topRight), new(hBR, bottomRight)],
                scale: 1.0);

            CollectionAssert.AreEquivalent(new[] { hTR, hBR }, partners.Select(x => x.Handle).ToArray());
        }

        [TestMethod]
        public void FindAdjacentSplitPartnersSkipsOccludedBackgroundWindowByZOrder()
        {
            var left = Rectangle.OffsetAndSize(0, 0, 960, 1040);
            var frontRight = Rectangle.OffsetAndSize(960, 0, 960, 1040);
            var occludedRight = Rectangle.OffsetAndSize(962, 0, 958, 1040);
            var hFront = new IntPtr(0x00610021);
            var hBack = new IntPtr(0x00610022);

            var partners = TilingService.FindAdjacentSplitPartners(
                left,
                TilingService.SplitResizeEdge.Right,
                [new(hFront, frontRight), new(hBack, occludedRight)],
                scale: 1.0);

            CollectionAssert.AreEqual(new[] { hFront }, partners.Select(x => x.Handle).ToArray());
        }

        [TestMethod]
        public void FindAdjacentSplitPartnersIgnoresOuterEdgesAndDistantWindows()
        {
            var left = Rectangle.OffsetAndSize(0, 0, 960, 1040);
            var distantRight = Rectangle.OffsetAndSize(1100, 0, 820, 1040);
            var hDistant = new IntPtr(0x00610031);

            Assert.AreEqual(0, TilingService.FindAdjacentSplitPartners(
                left,
                TilingService.SplitResizeEdge.Left,
                [new(hDistant, distantRight)],
                scale: 1.0).Count);

            Assert.AreEqual(0, TilingService.FindAdjacentSplitPartners(
                left,
                TilingService.SplitResizeEdge.Right,
                [new(hDistant, distantRight)],
                scale: 1.0).Count);
        }

        [TestMethod]
        public void ComputeCoupledPartnerRectSnapsFlushAndClampsToMinSizeWithinWorkArea()
        {
            var rightBase = Rectangle.OffsetAndSize(960, 0, 960, 1040);
            var expandedLeft = new Rectangle(0, 0, 1200, 1040);

            var updatedRight = TilingService.ComputeCoupledPartnerRect(
                rightBase,
                TilingService.SplitResizeEdge.Right,
                expandedLeft,
                WorkArea,
                minWidth: 200,
                minHeight: 150);
            Assert.AreEqual(1200, updatedRight.Left);
            Assert.AreEqual(1920, updatedRight.Right);
            Assert.AreEqual(0, updatedRight.Top);
            Assert.AreEqual(1040, updatedRight.Bottom);

            // Exceeding partner minimum width clamps partner edge cleanly
            var overExpandedLeft = new Rectangle(0, 0, 1850, 1040);
            var clampedRight = TilingService.ComputeCoupledPartnerRect(
                rightBase,
                TilingService.SplitResizeEdge.Right,
                overExpandedLeft,
                WorkArea,
                minWidth: 200,
                minHeight: 150);
            Assert.AreEqual(1720, clampedRight.Left);
            Assert.AreEqual(200, clampedRight.Width);

            // Horizontal split (Top/Bottom)
            var bottomBase = Rectangle.OffsetAndSize(0, 520, 1920, 520);
            var tallerTop = new Rectangle(0, 0, 1920, 700);
            var updatedBottom = TilingService.ComputeCoupledPartnerRect(
                bottomBase,
                TilingService.SplitResizeEdge.Bottom,
                tallerTop,
                WorkArea,
                minWidth: 200,
                minHeight: 150);
            Assert.AreEqual(700, updatedBottom.Top);
            Assert.AreEqual(1040, updatedBottom.Bottom);
            Assert.AreEqual(0, updatedBottom.Left);
            Assert.AreEqual(1920, updatedBottom.Right);
        }

        [TestMethod]
        public void ComputeDividerOverlayRectCentersOnSharedEdgeForVerticalAndHorizontal()
        {
            var left = Rectangle.OffsetAndSize(0, 0, 1000, 1040);
            var right = Rectangle.OffsetAndSize(1000, 0, 920, 1040);

            var vOverlay = TilingService.ComputeDividerOverlayRect(
                left,
                TilingService.SplitResizeEdge.Right,
                [right],
                WorkArea,
                scale: 1.0);
            Assert.AreEqual(1000, (vOverlay.Left + vOverlay.Right) / 2);
            Assert.AreEqual(0, vOverlay.Top);
            Assert.AreEqual(1040, vOverlay.Bottom);

            var top = Rectangle.OffsetAndSize(0, 0, 1920, 600);
            var bottom = Rectangle.OffsetAndSize(0, 600, 1920, 440);

            var hOverlay = TilingService.ComputeDividerOverlayRect(
                top,
                TilingService.SplitResizeEdge.Bottom,
                [bottom],
                WorkArea,
                scale: 1.0);
            Assert.AreEqual(600, (hOverlay.Top + hOverlay.Bottom) / 2);
            Assert.AreEqual(0, hOverlay.Left);
            Assert.AreEqual(1920, hOverlay.Right);
        }

        [TestMethod]
        public void TryDetectOverflowMinSizeIgnoresAsyncLagAndDetectsTrueOverflow()
        {
            var rightBase = Rectangle.OffsetAndSize(960, 0, 960, 1040);

            // Async SetWindowPos lag: partner is still at its old width (960) and Right edge did NOT overflow base Right (1920)
            bool lagDetectedRight = TilingService.TryDetectOverflowMinSize(
                TilingService.SplitResizeEdge.Right,
                rightBase,
                actualVisibleRect: rightBase,
                lastRequestedLeft: 975,
                lastRequestedTop: 0,
                lastRequestedWidth: 945,
                lastRequestedHeight: 1040,
                out int lagMinW,
                out int lagMinH);
            Assert.IsFalse(lagDetectedRight);
            Assert.AreEqual(0, lagMinW);
            Assert.AreEqual(0, lagMinH);

            // True OS min-width overflow: Left moved to 1500 as requested, but Right overflowed to 2000 (> 1920 + 4)
            var overflowRight = new Rectangle(1500, 0, 2000, 1040);
            bool trueOverflowRight = TilingService.TryDetectOverflowMinSize(
                TilingService.SplitResizeEdge.Right,
                rightBase,
                actualVisibleRect: overflowRight,
                lastRequestedLeft: 1500,
                lastRequestedTop: 0,
                lastRequestedWidth: 420,
                lastRequestedHeight: 1040,
                out int clampedMinW,
                out int clampedMinH);
            Assert.IsTrue(trueOverflowRight);
            Assert.AreEqual(500, clampedMinW);
            Assert.AreEqual(0, clampedMinH);

            var bottomBase = Rectangle.OffsetAndSize(0, 520, 1920, 520);

            // Async lag on bottom split must NOT lock ObservedMinHeight
            bool lagDetectedBottom = TilingService.TryDetectOverflowMinSize(
                TilingService.SplitResizeEdge.Bottom,
                bottomBase,
                actualVisibleRect: bottomBase,
                lastRequestedLeft: 0,
                lastRequestedTop: 550,
                lastRequestedWidth: 1920,
                lastRequestedHeight: 490,
                out _,
                out int lagBottomH);
            Assert.IsFalse(lagDetectedBottom);
            Assert.AreEqual(0, lagBottomH);

            // True OS min-height overflow on bottom split
            var overflowBottom = new Rectangle(0, 820, 1920, 1120);
            bool trueOverflowBottom = TilingService.TryDetectOverflowMinSize(
                TilingService.SplitResizeEdge.Bottom,
                bottomBase,
                actualVisibleRect: overflowBottom,
                lastRequestedLeft: 0,
                lastRequestedTop: 820,
                lastRequestedWidth: 1920,
                lastRequestedHeight: 220,
                out _,
                out int clampedMinH2);
            Assert.IsTrue(trueOverflowBottom);
            Assert.AreEqual(300, clampedMinH2);

            // Left and Top edges never lock dynamically (anchored at Left/Top by Win32)
            var leftBase = Rectangle.OffsetAndSize(0, 0, 960, 1040);
            Assert.IsFalse(TilingService.TryDetectOverflowMinSize(
                TilingService.SplitResizeEdge.Left,
                leftBase,
                actualVisibleRect: leftBase,
                lastRequestedLeft: 0,
                lastRequestedTop: 0,
                lastRequestedWidth: 500,
                lastRequestedHeight: 1040,
                out _,
                out _));

            var topBase = Rectangle.OffsetAndSize(0, 0, 1920, 520);
            Assert.IsFalse(TilingService.TryDetectOverflowMinSize(
                TilingService.SplitResizeEdge.Top,
                topBase,
                actualVisibleRect: topBase,
                lastRequestedLeft: 0,
                lastRequestedTop: 0,
                lastRequestedWidth: 1920,
                lastRequestedHeight: 300,
                out _,
                out _));
        }
    }
}
