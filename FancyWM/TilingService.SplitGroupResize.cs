using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

using FancyWM.DllImports;
using FancyWM.Utilities;

using WinMan;

namespace FancyWM
{
    partial class TilingService
    {
        internal enum SplitResizeEdge
        {
            None = 0,
            Left = 1,
            Right = 2,
            Top = 3,
            Bottom = 4,
        }

        internal readonly record struct SplitPartnerCandidate(IntPtr Handle, Rectangle VisibleRect);

        private sealed class CoupledSplitPartnerState
        {
            public required IWindow Window { get; init; }
            public Rectangle BaseVisibleRect { get; set; }
            public Rectangle CachedFrameMargins { get; set; }
            public Rectangle LastAppliedRawRect { get; set; }
            public int LastRequestedLeft { get; set; }
            public int LastRequestedTop { get; set; }
            public int LastRequestedWidth { get; set; }
            public int LastRequestedHeight { get; set; }
            public int ObservedMinWidth { get; set; }
            public int ObservedMinHeight { get; set; }
            public bool WasModified { get; set; }
        }

        private const int VK_CONTROL = 0x11;
        private const int DWMWA_CLOAKED = 14;
        private const int DefaultCoupledMinWidth = 160;
        private const int DefaultCoupledMinHeight = 120;

        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
        private static extern int DwmGetWindowAttributeInt(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        private static readonly ConcurrentDictionary<IntPtr, HashSet<IntPtr>> s_coupledSplitGroups = new();
        private static readonly object s_coupledSplitGroupsLock = new();

        private SplitResizeEdge m_activeResizeEdge = SplitResizeEdge.None;
        private Rectangle m_resizeStartVisibleRect;
        private readonly List<CoupledSplitPartnerState> m_activeCoupledPartners = [];
        private bool m_coupledResizeActive;
        private bool m_coupledPartnersEverModified;
        private Rectangle? m_lastSplitDividerRect;
        private bool m_lastSplitDividerVertical = true;
        private string? m_lastSplitDividerLabel;
        private TimeSpan m_resizeButtonUpTime = TimeSpan.Zero;

        private static bool IsControlKeyDown() => (PInvoke.GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;

        private static bool IsWindowCloaked(IntPtr hwnd)
        {
            try
            {
                return hwnd != IntPtr.Zero &&
                       DwmGetWindowAttributeInt(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 &&
                       cloaked != 0;
            }
            catch
            {
                return false;
            }
        }

        internal static SplitResizeEdge DetectResizeEdgeFromHitTest(int hitTest)
        {
            return hitTest switch
            {
                HT_LEFT => SplitResizeEdge.Left,
                HT_RIGHT => SplitResizeEdge.Right,
                HT_TOP => SplitResizeEdge.Top,
                HT_BOTTOM => SplitResizeEdge.Bottom,
                _ => SplitResizeEdge.None,
            };
        }

        internal static SplitResizeEdge DetectResizeEdgeFromGeometry(Rectangle initialRect, Rectangle currentRect)
        {
            if (initialRect.Width <= 0 || initialRect.Height <= 0 ||
                currentRect.Width <= 0 || currentRect.Height <= 0)
            {
                return SplitResizeEdge.None;
            }

            int dL = Math.Abs(currentRect.Left - initialRect.Left);
            int dR = Math.Abs(currentRect.Right - initialRect.Right);
            int dT = Math.Abs(currentRect.Top - initialRect.Top);
            int dB = Math.Abs(currentRect.Bottom - initialRect.Bottom);

            if (dR >= 2 && dL <= 2 && dT <= 2 && dB <= 2) return SplitResizeEdge.Right;
            if (dL >= 2 && dR <= 2 && dT <= 2 && dB <= 2) return SplitResizeEdge.Left;
            if (dB >= 2 && dT <= 2 && dL <= 2 && dR <= 2) return SplitResizeEdge.Bottom;
            if (dT >= 2 && dB <= 2 && dL <= 2 && dR <= 2) return SplitResizeEdge.Top;

            return SplitResizeEdge.None;
        }

        internal static List<SplitPartnerCandidate> FindAdjacentSplitPartners(
            Rectangle sourceRect,
            SplitResizeEdge edge,
            IReadOnlyList<SplitPartnerCandidate> zOrderedCandidates,
            double scale)
        {
            var result = new List<SplitPartnerCandidate>();
            if (edge == SplitResizeEdge.None || sourceRect.Width <= 0 || sourceRect.Height <= 0)
            {
                return result;
            }

            int edgeTol = Math.Max(24, (int)Math.Round(24.0 * Math.Max(1.0, scale)));
            var covered = new List<(int Start, int End)>();

            foreach (var cand in zOrderedCandidates)
            {
                var r = cand.VisibleRect;
                if (r.Width <= 0 || r.Height <= 0)
                {
                    continue;
                }

                bool facingEdge = edge switch
                {
                    SplitResizeEdge.Right => Math.Abs(r.Left - sourceRect.Right) <= edgeTol && r.Right > sourceRect.Right + 40,
                    SplitResizeEdge.Left => Math.Abs(r.Right - sourceRect.Left) <= edgeTol && r.Left < sourceRect.Left - 40,
                    SplitResizeEdge.Bottom => Math.Abs(r.Top - sourceRect.Bottom) <= edgeTol && r.Bottom > sourceRect.Bottom + 40,
                    SplitResizeEdge.Top => Math.Abs(r.Bottom - sourceRect.Top) <= edgeTol && r.Top < sourceRect.Top - 40,
                    _ => false,
                };
                if (!facingEdge)
                {
                    continue;
                }

                int ovStart, ovEnd, candSpan;
                if (edge is SplitResizeEdge.Left or SplitResizeEdge.Right)
                {
                    ovStart = Math.Max(sourceRect.Top, r.Top);
                    ovEnd = Math.Min(sourceRect.Bottom, r.Bottom);
                    candSpan = r.Height;
                }
                else
                {
                    ovStart = Math.Max(sourceRect.Left, r.Left);
                    ovEnd = Math.Min(sourceRect.Right, r.Right);
                    candSpan = r.Width;
                }

                int ovLen = ovEnd - ovStart;
                if (ovLen < 40 || ovLen < (int)(candSpan * 0.50))
                {
                    continue;
                }

                int uncoveredLen = ComputeUncoveredLength(ovStart, ovEnd, covered);
                if (uncoveredLen < 40 || uncoveredLen < (int)(ovLen * 0.50))
                {
                    continue;
                }

                result.Add(cand);
                MergeCoveredInterval(covered, ovStart, ovEnd);
            }

            return result;
        }

        private static int ComputeUncoveredLength(int start, int end, List<(int Start, int End)> mergedIntervals)
        {
            int length = end - start;
            if (length <= 0 || mergedIntervals.Count == 0)
            {
                return Math.Max(0, length);
            }

            int coveredLen = 0;
            foreach (var interval in mergedIntervals)
            {
                int s = Math.Max(start, interval.Start);
                int e = Math.Min(end, interval.End);
                if (e > s)
                {
                    coveredLen += e - s;
                }
            }
            return Math.Max(0, length - coveredLen);
        }

        private static void MergeCoveredInterval(List<(int Start, int End)> intervals, int start, int end)
        {
            intervals.Add((start, end));
            intervals.Sort((a, b) => a.Start.CompareTo(b.Start));

            int writeIdx = 0;
            for (int i = 1; i < intervals.Count; i++)
            {
                if (intervals[i].Start <= intervals[writeIdx].End)
                {
                    intervals[writeIdx] = (intervals[writeIdx].Start, Math.Max(intervals[writeIdx].End, intervals[i].End));
                }
                else
                {
                    writeIdx++;
                    intervals[writeIdx] = intervals[i];
                }
            }
            if (intervals.Count > writeIdx + 1)
            {
                intervals.RemoveRange(writeIdx + 1, intervals.Count - (writeIdx + 1));
            }
        }

        internal static Rectangle ComputeCoupledPartnerRect(
            Rectangle partnerBaseRect,
            SplitResizeEdge edge,
            Rectangle sourceRect,
            Rectangle workArea,
            int minWidth = DefaultCoupledMinWidth,
            int minHeight = DefaultCoupledMinHeight)
        {
            int effMinW = Math.Clamp(minWidth, 100, Math.Max(100, workArea.Width));
            int effMinH = Math.Clamp(minHeight, 80, Math.Max(80, workArea.Height));

            switch (edge)
            {
                case SplitResizeEdge.Right:
                {
                    int anchorRight = partnerBaseRect.Right;
                    int maxLeft = Math.Max(workArea.Left, anchorRight - effMinW);
                    int newLeft = Math.Clamp(sourceRect.Right, workArea.Left, maxLeft);
                    return new Rectangle(newLeft, partnerBaseRect.Top, anchorRight, partnerBaseRect.Bottom);
                }
                case SplitResizeEdge.Left:
                {
                    int anchorLeft = partnerBaseRect.Left;
                    int minRight = Math.Min(workArea.Right, anchorLeft + effMinW);
                    int newRight = Math.Clamp(sourceRect.Left, minRight, workArea.Right);
                    return new Rectangle(anchorLeft, partnerBaseRect.Top, newRight, partnerBaseRect.Bottom);
                }
                case SplitResizeEdge.Bottom:
                {
                    int anchorBottom = partnerBaseRect.Bottom;
                    int maxTop = Math.Max(workArea.Top, anchorBottom - effMinH);
                    int newTop = Math.Clamp(sourceRect.Bottom, workArea.Top, maxTop);
                    return new Rectangle(partnerBaseRect.Left, newTop, partnerBaseRect.Right, anchorBottom);
                }
                case SplitResizeEdge.Top:
                {
                    int anchorTop = partnerBaseRect.Top;
                    int minBottom = Math.Min(workArea.Bottom, anchorTop + effMinH);
                    int newBottom = Math.Clamp(sourceRect.Top, minBottom, workArea.Bottom);
                    return new Rectangle(partnerBaseRect.Left, anchorTop, partnerBaseRect.Right, newBottom);
                }
                default:
                    return partnerBaseRect;
            }
        }

        internal static Rectangle ComputeDividerOverlayRect(
            Rectangle sourceRect,
            SplitResizeEdge edge,
            IReadOnlyList<Rectangle> partnerRects,
            Rectangle workArea,
            double scale)
        {
            double s = Math.Max(1.0, scale);
            if (edge is SplitResizeEdge.Left or SplitResizeEdge.Right)
            {
                int splitX = edge == SplitResizeEdge.Right ? sourceRect.Right : sourceRect.Left;
                int spanTop = sourceRect.Top;
                int spanBottom = sourceRect.Bottom;
                if (partnerRects.Count > 0)
                {
                    int minTop = int.MaxValue;
                    int maxBottom = int.MinValue;
                    foreach (var p in partnerRects)
                    {
                        int ovT = Math.Max(sourceRect.Top, p.Top);
                        int ovB = Math.Min(sourceRect.Bottom, p.Bottom);
                        if (ovB > ovT)
                        {
                            if (ovT < minTop) minTop = ovT;
                            if (ovB > maxBottom) maxBottom = ovB;
                        }
                    }
                    if (maxBottom > minTop)
                    {
                        spanTop = minTop;
                        spanBottom = maxBottom;
                    }
                }
                spanTop = Math.Clamp(spanTop, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - 2));
                spanBottom = Math.Clamp(spanBottom, spanTop + 1, workArea.Bottom);
                int bandW = Math.Max(180, (int)Math.Round(190.0 * s));
                return new Rectangle(splitX - bandW / 2, spanTop, splitX + bandW / 2, spanBottom);
            }

            int splitY = edge == SplitResizeEdge.Bottom ? sourceRect.Bottom : sourceRect.Top;
            int spanLeft = sourceRect.Left;
            int spanRight = sourceRect.Right;
            if (partnerRects.Count > 0)
            {
                int minLeft = int.MaxValue;
                int maxRight = int.MinValue;
                foreach (var p in partnerRects)
                {
                    int ovL = Math.Max(sourceRect.Left, p.Left);
                    int ovR = Math.Min(sourceRect.Right, p.Right);
                    if (ovR > ovL)
                    {
                        if (ovL < minLeft) minLeft = ovL;
                        if (ovR > maxRight) maxRight = ovR;
                    }
                }
                if (maxRight > minLeft)
                {
                    spanLeft = minLeft;
                    spanRight = maxRight;
                }
            }
            spanLeft = Math.Clamp(spanLeft, workArea.Left, Math.Max(workArea.Left, workArea.Right - 2));
            spanRight = Math.Clamp(spanRight, spanLeft + 1, workArea.Right);
            int bandH = Math.Max(46, (int)Math.Round(52.0 * s));
            return new Rectangle(spanLeft, splitY - bandH / 2, spanRight, splitY + bandH / 2);
        }

        private void SetSplitDividerOverlay(Rectangle? rect, bool isVertical, string? label)
        {
            if (m_lastSplitDividerRect == rect &&
                m_lastSplitDividerVertical == isVertical &&
                string.Equals(m_lastSplitDividerLabel, label, StringComparison.Ordinal))
            {
                return;
            }

            m_lastSplitDividerRect = rect;
            m_lastSplitDividerVertical = isVertical;
            m_lastSplitDividerLabel = label;

            void Apply()
            {
                m_gui.IsSplitDividerVertical = isVertical;
                m_gui.SplitDividerLabel = label;
                m_gui.SplitDividerRectangle = rect;
                if (rect.HasValue)
                {
                    m_gui.EnsureTopmost();
                }
            }

            if (m_dispatcher.CheckAccess())
            {
                Apply();
            }
            else
            {
                _ = m_dispatcher.InvokeAsync(Apply);
            }
        }

        private static void RecordCoupledGroupHandles(IntPtr sourceHwnd, IReadOnlyList<IntPtr> partnerHwnds)
        {
            if (sourceHwnd == IntPtr.Zero || partnerHwnds.Count == 0)
            {
                return;
            }

            lock (s_coupledSplitGroupsLock)
            {
                if (!s_coupledSplitGroups.TryGetValue(sourceHwnd, out var sourceSet))
                {
                    sourceSet = [];
                    s_coupledSplitGroups[sourceHwnd] = sourceSet;
                }
                sourceSet.Clear();
                foreach (var ph in partnerHwnds)
                {
                    if (ph == IntPtr.Zero || ph == sourceHwnd)
                    {
                        continue;
                    }
                    sourceSet.Add(ph);
                    if (!s_coupledSplitGroups.TryGetValue(ph, out var partnerSet))
                    {
                        partnerSet = [];
                        s_coupledSplitGroups[ph] = partnerSet;
                    }
                    partnerSet.Add(sourceHwnd);
                }
            }
        }

        private static void RemoveWindowFromCoupledGroups(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            lock (s_coupledSplitGroupsLock)
            {
                if (s_coupledSplitGroups.TryRemove(hwnd, out var peers))
                {
                    foreach (var peer in peers)
                    {
                        if (s_coupledSplitGroups.TryGetValue(peer, out var peerSet))
                        {
                            peerSet.Remove(hwnd);
                            if (peerSet.Count == 0)
                            {
                                s_coupledSplitGroups.TryRemove(peer, out _);
                            }
                        }
                    }
                }
            }
        }

        private void BeginResizeSession(IWindow window, Rectangle startVisibleRect, int? hitTest)
        {
            ResetCoupledSplitResizeState();
            m_resizeStartVisibleRect = startVisibleRect;
            m_activeResizeEdge = hitTest.HasValue ? DetectResizeEdgeFromHitTest(hitTest.Value) : SplitResizeEdge.None;
            m_resizeButtonUpTime = TimeSpan.Zero;
            StartDragTrackingTimer();

            if (IsControlKeyDown())
            {
                UpdateCoupledSplitResize(window);
            }
        }

        private void DiscoverCoupledPartners(IWindow sourceWindow, Rectangle curVis, Rectangle startVis, SplitResizeEdge edge)
        {
            IReadOnlyList<IWindow> snapshot;
            IComparer<IWindow> zOrderComparer;
            IVirtualDesktop? currentDesktop;
            try
            {
                snapshot = m_workspace.GetSnapshot();
                zOrderComparer = m_workspace.CreateSnapshotZOrderComparer();
                currentDesktop = m_workspace.VirtualDesktopManager.CurrentDesktop;
            }
            catch (Exception ex)
            {
                m_logger.Debug(ex, "[SplitGroup] Failed to query workspace snapshot for coupled resize");
                return;
            }

            var selfPid = (uint)Environment.ProcessId;
            var windowByHandle = new Dictionary<IntPtr, IWindow>();
            var candidates = new List<SplitPartnerCandidate>();

            foreach (var w in snapshot.OrderByDescending(x => x, zOrderComparer))
            {
                try
                {
                    if (w.Equals(sourceWindow) || !w.IsAlive || w.Handle == IntPtr.Zero)
                    {
                        continue;
                    }
                    if (!w.CanResize || w.IsTopmost || w.State != WindowState.Restored)
                    {
                        continue;
                    }
                    if (IsZoomed(w.Handle) || IsIconic(w.Handle) || IsWindowCloaked(w.Handle))
                    {
                        continue;
                    }
                    _ = GetWindowThreadProcessId(w.Handle, out uint pid);
                    if (pid == 0 || pid == selfPid)
                    {
                        continue;
                    }
                    if (m_exclusionMatchers.Any(m => m.Matches(w)))
                    {
                        continue;
                    }
                    if (currentDesktop != null && !currentDesktop.HasWindow(w))
                    {
                        continue;
                    }

                    var vis = GetVisibleWindowRectangle(w);
                    if (vis.Width < 100 || vis.Height < 80)
                    {
                        continue;
                    }
                    if (!IsPointOwnedByThisDisplay(vis.Center, out _))
                    {
                        continue;
                    }

                    windowByHandle[w.Handle] = w;
                    candidates.Add(new SplitPartnerCandidate(w.Handle, vis));
                }
                catch
                {
                }
            }

            if (candidates.Count == 0)
            {
                return;
            }

            double scale = m_display.Scaling > 0 ? m_display.Scaling : 1.0;
            var matched = FindAdjacentSplitPartners(curVis, edge, candidates, scale);
            if (matched.Count == 0 && startVis.Width > 0 && startVis.Height > 0 && startVis != curVis)
            {
                matched = FindAdjacentSplitPartners(startVis, edge, candidates, scale);
            }

            if (matched.Count == 0)
            {
                HashSet<IntPtr>? prevPartnerHandles = null;
                lock (s_coupledSplitGroupsLock)
                {
                    if (s_coupledSplitGroups.TryGetValue(sourceWindow.Handle, out var stored) && stored.Count > 0)
                    {
                        prevPartnerHandles = [.. stored];
                    }
                }
                if (prevPartnerHandles != null)
                {
                    var rememberedCandidates = candidates
                        .Where(c => prevPartnerHandles.Contains(c.Handle) && IsOnExpectedSideWithOverlap(curVis, c.VisibleRect, edge))
                        .ToList();
                    if (rememberedCandidates.Count > 0)
                    {
                        var covered = new List<(int Start, int End)>();
                        foreach (var cand in rememberedCandidates)
                        {
                            var r = cand.VisibleRect;
                            int ovStart = edge is SplitResizeEdge.Left or SplitResizeEdge.Right ? Math.Max(curVis.Top, r.Top) : Math.Max(curVis.Left, r.Left);
                            int ovEnd = edge is SplitResizeEdge.Left or SplitResizeEdge.Right ? Math.Min(curVis.Bottom, r.Bottom) : Math.Min(curVis.Right, r.Right);
                            int ovLen = ovEnd - ovStart;
                            if (ovLen >= 40 && ComputeUncoveredLength(ovStart, ovEnd, covered) >= (int)(ovLen * 0.50))
                            {
                                matched.Add(cand);
                                MergeCoveredInterval(covered, ovStart, ovEnd);
                            }
                        }
                    }
                }
            }

            if (matched.Count == 0)
            {
                return;
            }

            var partnerHandles = new List<IntPtr>(matched.Count);
            foreach (var m in matched)
            {
                if (!windowByHandle.TryGetValue(m.Handle, out var win))
                {
                    continue;
                }
                CancelPendingSnapSettle(m.Handle);
                using (m_ignoreRepositionSetLock.EnterScope())
                {
                    m_ignoreRepositionSet.Add(win);
                }
                m_activeCoupledPartners.Add(new CoupledSplitPartnerState
                {
                    Window = win,
                    BaseVisibleRect = m.VisibleRect,
                    CachedFrameMargins = GetAccurateFrameMargins(win),
                    ObservedMinWidth = DefaultCoupledMinWidth,
                    ObservedMinHeight = DefaultCoupledMinHeight,
                });
                partnerHandles.Add(m.Handle);
            }

            if (partnerHandles.Count > 0)
            {
                RecordCoupledGroupHandles(sourceWindow.Handle, partnerHandles);
                m_logger.Information("[SplitGroup] Auto-grouped {Count} partner window(s) with {Source} on {Edge} edge",
                    partnerHandles.Count, sourceWindow.DebugString(), edge);
            }
        }

        private static bool IsOnExpectedSideWithOverlap(Rectangle sourceRect, Rectangle candRect, SplitResizeEdge edge)
        {
            bool sideOk = edge switch
            {
                SplitResizeEdge.Right => candRect.Right > sourceRect.Right + 40 && candRect.Left >= sourceRect.Left + 40,
                SplitResizeEdge.Left => candRect.Left < sourceRect.Left - 40 && candRect.Right <= sourceRect.Right - 40,
                SplitResizeEdge.Bottom => candRect.Bottom > sourceRect.Bottom + 40 && candRect.Top >= sourceRect.Top + 40,
                SplitResizeEdge.Top => candRect.Top < sourceRect.Top - 40 && candRect.Bottom <= sourceRect.Bottom - 40,
                _ => false,
            };
            if (!sideOk)
            {
                return false;
            }
            if (edge is SplitResizeEdge.Left or SplitResizeEdge.Right)
            {
                int ov = Math.Min(sourceRect.Bottom, candRect.Bottom) - Math.Max(sourceRect.Top, candRect.Top);
                return ov >= 40 && ov >= (int)(candRect.Height * 0.50);
            }
            int hOv = Math.Min(sourceRect.Right, candRect.Right) - Math.Max(sourceRect.Left, candRect.Left);
            return hOv >= 40 && hOv >= (int)(candRect.Width * 0.50);
        }

        internal static bool TryDetectOverflowMinSize(
            SplitResizeEdge edge,
            Rectangle baseVisibleRect,
            Rectangle actualVisibleRect,
            int lastRequestedLeft,
            int lastRequestedTop,
            int lastRequestedWidth,
            int lastRequestedHeight,
            out int clampedMinWidth,
            out int clampedMinHeight)
        {
            clampedMinWidth = 0;
            clampedMinHeight = 0;

            if (actualVisibleRect.Width <= 0 || actualVisibleRect.Height <= 0)
            {
                return false;
            }

            if (edge == SplitResizeEdge.Right &&
                lastRequestedWidth > 0 &&
                actualVisibleRect.Right > baseVisibleRect.Right + 4 &&
                Math.Abs(actualVisibleRect.Left - lastRequestedLeft) <= 6 &&
                actualVisibleRect.Width > lastRequestedWidth + 6)
            {
                clampedMinWidth = actualVisibleRect.Width;
                return true;
            }

            if (edge == SplitResizeEdge.Bottom &&
                lastRequestedHeight > 0 &&
                actualVisibleRect.Bottom > baseVisibleRect.Bottom + 4 &&
                Math.Abs(actualVisibleRect.Top - lastRequestedTop) <= 6 &&
                actualVisibleRect.Height > lastRequestedHeight + 6)
            {
                clampedMinHeight = actualVisibleRect.Height;
                return true;
            }

            return false;
        }

        private Rectangle ApplyCoupledPartnerGeometryLive(
            CoupledSplitPartnerState partner,
            SplitResizeEdge edge,
            Rectangle sourceRect,
            Rectangle workArea)
        {
            IntPtr hwnd = partner.Window.Handle;
            if (hwnd == IntPtr.Zero || !partner.Window.IsAlive)
            {
                return partner.BaseVisibleRect;
            }

            if (partner.WasModified)
            {
                var actualVis = GetVisibleWindowRectangle(partner.Window);
                if (TryDetectOverflowMinSize(
                    edge,
                    partner.BaseVisibleRect,
                    actualVis,
                    partner.LastRequestedLeft,
                    partner.LastRequestedTop,
                    partner.LastRequestedWidth,
                    partner.LastRequestedHeight,
                    out int clampedMinW,
                    out int clampedMinH))
                {
                    if (clampedMinW > 0)
                    {
                        partner.ObservedMinWidth = Math.Max(partner.ObservedMinWidth, clampedMinW);
                    }
                    if (clampedMinH > 0)
                    {
                        partner.ObservedMinHeight = Math.Max(partner.ObservedMinHeight, clampedMinH);
                    }
                }
            }

            var targetVisRect = ComputeCoupledPartnerRect(
                partner.BaseVisibleRect,
                edge,
                sourceRect,
                workArea,
                partner.ObservedMinWidth,
                partner.ObservedMinHeight);

            var frame = partner.CachedFrameMargins;
            var adjustedRect = new Rectangle(
                left: targetVisRect.Left - frame.Left,
                top: targetVisRect.Top - frame.Top,
                right: targetVisRect.Right + frame.Right,
                bottom: targetVisRect.Bottom + frame.Bottom);

            if (adjustedRect == partner.LastAppliedRawRect)
            {
                return targetVisRect;
            }

            s_lastProgrammaticApplyTicks[hwnd] = Environment.TickCount64;
            SetWindowPosNative(
                hwnd,
                IntPtr.Zero,
                adjustedRect.Left,
                adjustedRect.Top,
                adjustedRect.Width,
                adjustedRect.Height,
                SWP_NOZORDER_FLAG | SWP_NOACTIVATE_FLAG | SWP_ASYNCWINDOWPOS_FLAG);

            partner.LastAppliedRawRect = adjustedRect;
            partner.LastRequestedLeft = targetVisRect.Left;
            partner.LastRequestedTop = targetVisRect.Top;
            partner.LastRequestedWidth = targetVisRect.Width;
            partner.LastRequestedHeight = targetVisRect.Height;
            partner.WasModified = true;
            return targetVisRect;
        }

        private void UpdateCoupledSplitResize(IWindow window)
        {
            if (!m_active || m_currentInteraction != UserInteraction.Resizing || !window.IsAlive)
            {
                return;
            }

            var curVis = GetVisibleWindowRectangle(window);
            if (curVis.Width <= 0 || curVis.Height <= 0)
            {
                return;
            }

            if (!IsPointOwnedByThisDisplay(curVis.Center, out _) &&
                (m_resizeStartVisibleRect.Width <= 0 || !IsPointOwnedByThisDisplay(m_resizeStartVisibleRect.Center, out _)))
            {
                return;
            }

            if (m_activeResizeEdge == SplitResizeEdge.None)
            {
                m_activeResizeEdge = DetectResizeEdgeFromGeometry(m_resizeStartVisibleRect, curVis);
                if (m_activeResizeEdge == SplitResizeEdge.None)
                {
                    SetSplitDividerOverlay(null, true, null);
                    return;
                }
            }

            if (!IsControlKeyDown())
            {
                if (m_coupledResizeActive)
                {
                    m_coupledResizeActive = false;
                    SetSplitDividerOverlay(null, true, null);
                }
                return;
            }

            if (m_activeCoupledPartners.Count == 0)
            {
                DiscoverCoupledPartners(window, curVis, m_resizeStartVisibleRect, m_activeResizeEdge);
            }

            if (m_activeCoupledPartners.Count == 0)
            {
                SetSplitDividerOverlay(null, true, null);
                return;
            }

            m_coupledResizeActive = true;
            var wa = m_display.WorkArea;
            var livePartnerRects = new List<Rectangle>(m_activeCoupledPartners.Count);

            foreach (var partner in m_activeCoupledPartners)
            {
                if (!partner.Window.IsAlive)
                {
                    continue;
                }
                var appliedRect = ApplyCoupledPartnerGeometryLive(partner, m_activeResizeEdge, curVis, wa);
                m_coupledPartnersEverModified = true;
                livePartnerRects.Add(appliedRect);
            }

            if (livePartnerRects.Count == 0)
            {
                m_coupledResizeActive = false;
                SetSplitDividerOverlay(null, true, null);
                return;
            }

            double uiScale = TilingOverlayRenderer.ComputeOverlayUiScale(
                m_display.Scaling,
                m_display.Bounds.Width,
                m_display.Bounds.Height);
            bool isVertical = m_activeResizeEdge is SplitResizeEdge.Left or SplitResizeEdge.Right;
            var dividerRect = ComputeDividerOverlayRect(curVis, m_activeResizeEdge, livePartnerRects, wa, uiScale);
            string label = $"Ctrl 联动 ({livePartnerRects.Count + 1} 窗成组)";
            SetSplitDividerOverlay(dividerRect, isVertical, label);
        }

        private void EndResizeSession(IWindow? sourceWindow, Rectangle? finalSourceVis, bool applyFinalAlignment)
        {
            SetSplitDividerOverlay(null, true, null);

            var edge = m_activeResizeEdge;
            var partners = m_activeCoupledPartners.Count > 0 ? m_activeCoupledPartners.ToList() : null;
            m_activeCoupledPartners.Clear();
            m_activeResizeEdge = SplitResizeEdge.None;
            m_coupledResizeActive = false;
            m_coupledPartnersEverModified = false;
            m_resizeStartVisibleRect = default;
            m_resizeButtonUpTime = TimeSpan.Zero;

            if (partners == null)
            {
                return;
            }

            var wa = m_display.WorkArea;
            foreach (var p in partners)
            {
                try
                {
                    if (applyFinalAlignment && finalSourceVis.HasValue && edge != SplitResizeEdge.None && p.Window.IsAlive)
                    {
                        var targetRect = ComputeCoupledPartnerRect(
                            p.BaseVisibleRect,
                            edge,
                            finalSourceVis.Value,
                            wa,
                            p.ObservedMinWidth,
                            p.ObservedMinHeight);
                        ApplyWindowGeometryCore(p.Window, targetRect, isResponsive: false);
                        var settledVis = GetVisibleWindowRectangle(p.Window);
                        if (edge == SplitResizeEdge.Right &&
                            settledVis.Width > 0 &&
                            settledVis.Right > p.BaseVisibleRect.Right + 4)
                        {
                            var reanchored = new Rectangle(
                                Math.Max(wa.Left, p.BaseVisibleRect.Right - settledVis.Width),
                                p.BaseVisibleRect.Top,
                                p.BaseVisibleRect.Right,
                                p.BaseVisibleRect.Bottom);
                            ApplyWindowGeometryCore(p.Window, reanchored, isResponsive: false);
                        }
                        else if (edge == SplitResizeEdge.Bottom &&
                                 settledVis.Height > 0 &&
                                 settledVis.Bottom > p.BaseVisibleRect.Bottom + 4)
                        {
                            var reanchored = new Rectangle(
                                p.BaseVisibleRect.Left,
                                Math.Max(wa.Top, p.BaseVisibleRect.Bottom - settledVis.Height),
                                p.BaseVisibleRect.Right,
                                p.BaseVisibleRect.Bottom);
                            ApplyWindowGeometryCore(p.Window, reanchored, isResponsive: false);
                        }
                        p.WasModified = true;
                    }

                    if (p.WasModified && p.Window.IsAlive)
                    {
                        var finalPartnerVis = GetVisibleWindowRectangle(p.Window);
                        if (finalPartnerVis.Width > 0 && finalPartnerVis.Height > 0)
                        {
                            ClearSnapStateForManualResize(p.Window, finalPartnerVis, wa, recordMemory: true);
                        }
                    }
                }
                catch (Exception ex)
                {
                    m_logger.Debug(ex, "[SplitGroup] Failed to finalize coupled partner {Window}", p.Window.DebugString());
                }
                finally
                {
                    ScheduleIgnoreRepositionRemoval(p.Window, 60);
                }
            }
        }

        private void ResetCoupledSplitResizeState()
        {
            EndResizeSession(null, null, applyFinalAlignment: false);
        }
    }
}
