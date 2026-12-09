using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Clearinet
{
    public enum ColumnSortType
    {
        Text,           // case-insensitive string sort
        Numeric,        // numeric sort
        DateTime        // date/time sort
    }

    internal struct ColumnInfo
    {
        public ColumnSortType SortType;
        public Func<Exchange, string> Provider;
        /// <summary>
        /// Data field of a column the user added (dialog or QuickExec), which is saved across restarts. Null for built-in and script columns.
        /// </summary>
        public string UserDataField;
    }


    public class BetterLinkLabel : LinkLabel
    {
        protected override void WndProc(ref Message m)
        {
            // Treat rapid second click as a normal single click (WM_LBUTTONDOWN)
            // Otherwise, double-clicking a link will copy the link's text to the clipboard
            // because some dork checked that change into the static label control for Windows Vista
            // and left the company before anybody noticed.
            if (m.Msg == 0x0203) // WM_LBUTTONDBLCLK
            {
                m.Msg = 0x0201;
            }

            base.WndProc(ref m);
        }
    }
    /// <summary>
    /// This is a specialization of the ListView for the primary list of Exchanges at the left of the main UI.
    /// It is highly optimized for performance (including asynchronous batched updates), and it has a number
    /// of features that are specific to the needs of Clearinet.
    /// </summary>
    public class ExchangeListView : BetterListView
    {
        #region Events
        // public event EventHandler ItemShowProperties
        /// <summary>
        /// This event fires when one or more Exchanges is visibly added to the control.
        /// </summary>
        public Action OnExchangesAdded;
        #endregion Events

        public ExchangeListView()
        {
            sorter = new LVCSorter()
            {
                SortType = ColumnSortType.Numeric,
                Order = SortOrder.Ascending,
            };
            this.ListViewItemSorter = sorter;
            this.ItemDrag += ExchangeListView_ItemDrag;
            this.MouseClick += ExchangeListView_MouseClick;
            timer_AddPending = new Timer()
            {
                Interval = 80,      // Overridden elsewhere
                Enabled = false
            };
            timer_AddPending.Tick += timer_AddPendingTick;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                headerMenu?.Dispose();
                headerMenuFont?.Dispose();
                timer_AddPending?.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x007B /* WM_CONTEXTMENU */ && m.LParam != (IntPtr)(-1))
            {
                long coordinates = m.LParam.ToInt64();
                Point screenPoint = new Point(unchecked((short)coordinates), unchecked((short)(coordinates >> 16)));
                IntPtr header = Win32ListViewAPI.SendMessage(Handle, Win32ListViewAPI.LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
                if (header != IntPtr.Zero && Win32ListViewAPI.WindowFromPoint(screenPoint) == header)
                {
                    Point headerPoint = screenPoint;
                    if (!Win32ListViewAPI.ScreenToClient(header, ref headerPoint))
                        throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                    var hit = new Win32ListViewAPI.HDHITTESTINFO { pt = headerPoint };
                    int index = Win32ListViewAPI.SendMessage(header, Win32ListViewAPI.HDM_HITTEST, IntPtr.Zero, ref hit).ToInt32();
                    ShowHeaderMenu(index >= 0 && index < Columns.Count ? Columns[index] : null, screenPoint);
                    m.Result = IntPtr.Zero;
                    return;
                }
            }
            base.WndProc(ref m);
        }

        #region BatchedUpdates
        // For performance reasons, we want to coalesce additions, removals, and selection-state
        // updates to Exchanges in the Web Exchanges list. Otherwise, we end up doing tons of
        // redundant work.
        private bool _selectionChangePending;

        // Many parts of the app are dependent upon what items are selected in the Web Exchanges list,
        // and they'll do a lot of work in response to changes. We have conflicting goals here: we want
        // any changes in the list to be reacted to quickly (so the UI feels responsive) but we also do
        // not want to do redundant work.
        //
        // So, we'll coalesce events:
        // We'll defer raising the event until all pending window messages are processed.
        //
        // Windows processes all LVN_ITEMCHANGED notifications within the current message cycle
        // before moving to the next UI event, scheduling the event dispatch via BeginInvoke defers
        // execution until all selection state changes are finished.
        //
        // Previously, for our internal selection/unselection operations, we'd call
        // BeginUpdateSelection/EndUpdateSelection to suppress events until the operation is complete,
        // but this turned out to be basically redundant.
        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            // Trace.WriteLine("ExchangeListView::OnSelectedIndexChanged");

            // If we've got a pending selection change notification, don't raise another.
            if (_selectionChangePending) return;
            _selectionChangePending = true;

            // Postpone raising the event until all pending window messages in this cycle complete
            BeginInvoke((Action)(() =>
            {
                _selectionChangePending = false;
                base.OnSelectedIndexChanged(EventArgs.Empty);
            }));
        }

        /// <summary>
        /// Timer that queues pending updates. When it ticks, it collects the pending ListViewItems
        /// and adds them to the list in one shot.
        /// </summary>
        private System.Windows.Forms.Timer timer_AddPending;

        /// <summary>
        /// How long should Clearinet hold onto new Exchanges before adding them to the list?
        /// Controlled by "app.ui.exchangelist.updateinterval"
        /// </summary>
        internal uint updateIntervalMS
        {
            get => (uint)timer_AddPending.Interval;
            set
            {
                // TODO: Clamp between 15 and 2500 ?
                timer_AddPending.Interval = (int)value;
            }
        }
        private void timer_AddPendingTick(object sender, EventArgs e)
        {
            if (CApp.isClosing) return;
            MarkTimer mt = new MarkTimer($"AddPendingTick");
            bool bAtBottom = IsScrolledToBottom();
            mt.Mark("Got ScrollPosition");

            // CApp.Log.Log($"**Tick** Adding {qPendingLVI.Count} pending Exchanges to the list (atBottom={bAtBottom})");

            // Get the list of pending items to update on this tick.
            ListViewItem[] arrNewItems;
            lock (qPendingLVI)
            {
                mt.Mark("Acquired PendingItemLock");
                timer_AddPending.Enabled = false;
                arrNewItems = qPendingLVI.ToArray();
                qPendingLVI.Clear();
            }

            if (arrNewItems.Length < 1) return;

            // Now we actually add the new items....

            // TODO: Profiling suggested that a big problem was constantly
            // sorting and resorting the list as items were added. So try
            // detaching the sorter and then putting it back later.
            var sorter = this.ListViewItemSorter;
            try
            {
                BeginUpdate();
                this.ListViewItemSorter = null;
                mt.Mark($"Ready to AddRange({arrNewItems.Length})");
                Items.AddRange(arrNewItems);
                mt.Mark("Finished AddRange()");
            }
            finally
            {
                try
                {
                    EndUpdate();
                }
                finally
                {
                    ListViewItemSorter = sorter;
                    mt.Mark("ReassignedSorter()");
                }
            }

            // TODO: Should we trim here first, or add the items and trim in the Notify?

            arrNewItems = null;
            NotifyExchangesAdded(bAtBottom, mt);
            Trace.WriteLine(mt.Finish());
        }

        /// <summary>
        /// List of ListViewItem/Exchanges that should be added on the next tick of timer_addPending.
        /// </summary>
        private readonly List<ListViewItem> qPendingLVI = new List<ListViewItem>();


        /// <summary>
        /// Queues an item for addition to the list on the next update.
        /// </summary>
        /// <param name="lvi"></param>
        internal void EnqueueItem(ListViewItem lvi)
        {
            lock (qPendingLVI)
            {
                qPendingLVI.Add(lvi);
                timer_AddPending.Enabled = true;
            }
        }

        internal void FlushPending()
        {
            timer_AddPendingTick(null, null);
        }
        #endregion BatchedUpdates

        private void ScheduleTrimIfNeeded()
        {
            int iTrimTo = CApp.Prefs.GetInt32Pref("app.ui.exchangelist.keep_only");
            if (iTrimTo > 0 && Items.Count > iTrimTo)
            {
                LazyGigWorker.bookGig("TrimExchanges", 250, () =>
                {
                    CApp.UIInvokeAsync(() => Tail(iTrimTo));
                });
            }
        }

        private void NotifyExchangesAdded(bool bWasPreviouslyAtBottom, MarkTimer mt)
        {
            mt.Mark("BeforeScheduleTrimIfNeeded()");
            ScheduleTrimIfNeeded();
            mt.Mark("AfterScheduleTrimIfNeeded()");

            if (bWasPreviouslyAtBottom &&
                 CApp.Prefs.GetBoolPref("app.ui.exchangelist.autoscroll", true))
            {
                // PERF: This seems to take a ton of time (over a hundred milliseconds).
                // Among other optimizations, we should probably not do it if our app
                // isn't in the foreground.
                //
                //
                mt.Mark("AboutToScrollToBottom()");
                Win32UI.ScrollToBottom(this);
                // if (Items.Count > 0) EnsureVisible(Items.Count - 1);
                mt.Mark("ScrolledToBottom()");
            }

            // ISSUE: This should happen on an Async/background thread, and probably
            // ought to happen on a coalesced/LazyGigWorker
            mt.Mark("Before OnExchangesAdded()");
            OnExchangesAdded?.Invoke();
            mt.Mark("After OnExchangesAdded()");
        }

        private ContextMenuStrip headerMenu;
        private Font headerMenuFont;

        private void ShowHeaderMenu(ColumnHeader column, Point screenPoint)
        {
            headerMenu?.Dispose();
            headerMenuFont?.Dispose();
            headerMenu = new ContextMenuStrip();
            headerMenu.ShowCheckMargin = headerMenu.ShowImageMargin = false;
            headerMenuFont = new Font(headerMenu.Font, FontStyle.Bold);
            headerMenu.Items.Add(new ToolStripLabel((column?.Text ?? "Columns").Replace("&", "&&"))
            {
                Font = headerMenuFont,
                AutoToolTip = false
            });
            headerMenu.Items.Add("&Search this Column...", null, (sender, e) =>
            {
                string text = frmPrompt.GetUserString(new frmPrompt.PromptOptions
                {
                    Title = $"Search {column.Text}",
                    PromptText = $"Enter the string to search for in '{column.Text}':",
                    ReturnNullOnCancel = true,
                    OwnerWindow = FindForm()
                });
                if (text != null) SearchColumn(column, text);
            }).Enabled = column != null;
            headerMenu.Items.Add("&Flag duplicates", null, (sender, e) => FlagColumnDuplicates(column)).Enabled = column != null;
            headerMenu.Items.Add("&Hide this column", null, (sender, e) => HideOrRemoveColumn(column)).Enabled = column != null;
            headerMenu.Items.Add(new ToolStripSeparator());
            headerMenu.Items.Add("Ensure all columns are &visible", null, (sender, e) =>
            {
                foreach (ColumnHeader col in Columns) col.Width = Math.Max(60, col.Width);
            });
            headerMenu.Items.Add("&Add columns...", null, (sender, e) =>
            {
                using (var dlg = new frmELVAddColumn())
                {
                    dlg.ShowDialog(FindForm());
                }
            });
            if (CONFIG.isDarkMode) ThemeManager.SetDarkModeContextMenu(headerMenu);
            headerMenu.Show(screenPoint);
        }

        private void HideOrRemoveColumn(ColumnHeader column)
        {
            // For custom columns added by the user, remove them entirely
            if (column.Tag as ColumnInfo? is ColumnInfo ci && ci.UserDataField != null)
            {
                CApp.UI.lvExchanges.Columns.Remove(column);
            }
            else // otherwise, the best we can do is shrink it entirely.
            {
                column.Width = 0;
            }
        }

        private void SearchColumn(ColumnHeader column, string text)
        {
            int index = column.Index;
            if (index < 0)
            {
                CApp.UI.SetStatusText("The column is no longer available.");
                return;
            }
            CApp.UI.actSelectExchangesMatchingCriteria(x =>
                x.ViewItem.SubItems.Count > index && x.ViewItem.SubItems[index].Text.OICContains(text));
            if (SelectedCount > 0) EnsureVisible(SelectedIndices[0]);
            CApp.UI.SetStatusText($"Selected {SelectedCount} Exchanges where '{column.Text}'='{text}'.");
        }

        private void FlagColumnDuplicates(ColumnHeader column)
        {
            int index = column.Index;
            if (index < 0)
            {
                CApp.UI.SetStatusText("The column is no longer available.");
                return;
            }
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (ListViewItem item in Items)
            {
                if (item.SubItems.Count <= index) continue;
                string value = item.SubItems[index].Text;
                counts.TryGetValue(value, out int count);
                counts[value] = count + 1;
            }
            var duplicates = new List<Exchange>();
            foreach (ListViewItem item in Items)
            {
                if (item.SubItems.Count > index && counts[item.SubItems[index].Text] > 1 && item.Tag is Exchange exchange)
                    duplicates.Add(exchange);
            }
            CApp.UI.MarkExchanges(duplicates.ToArray(), "Orange");
            CApp.UI.SetStatusText($"Flagged {duplicates.Count} Exchanges with duplicate '{column.Text}' values.");
        }

        // lvi may be null, ixColumn may be -1 if no column was hit.
        public (ListViewItem lvi, int ixColumn) GetItemAndColumnAt(Point pt)
        {
            ListViewItem lvi = this.GetItemAt(pt.X, pt.Y);
            int ixColumn = -1;
            var hitInfo = HitTest(pt);
            if (hitInfo.Item != null && hitInfo.SubItem != null)
            {
                ixColumn = hitInfo.Item.SubItems.IndexOf(hitInfo.SubItem);
            }
            return (lvi, ixColumn);
        }

        private void ExchangeListView_MouseClick(object sender, MouseEventArgs e)
        {
            // When a user Alt+Clicks a column value, select all Exchanges that have the same value in that column.
            // If user Ctrl+Alt+Clicks, then add to the selection instead of replacing it.
            if (Keys.Alt == (Control.ModifierKeys & Keys.Alt) && e.Button == MouseButtons.Left)
            {
                var (lvi, ixColumn) = GetItemAndColumnAt(e.Location);
                if (lvi == null || ixColumn < 0) return;

                // "Picker mode"
                bool bGrowSelection = (Keys.Control == (Control.ModifierKeys & Keys.Control));

                selectMatchingColumn(lvi, ixColumn, bGrowSelection);
            }
        }

        internal void selectMatchingColumn(ListViewItem lvi, int ixColumn, bool bGrowSelection = false)
        {
            if (lvi == null || ixColumn < 0) return;
            string sFindText = lvi.SubItems[ixColumn].Text ?? string.Empty;

            // If the user clicked on the first column, we're gonna match on the icon rather than the unique ID string.
            int iIconIndex = (ixColumn == 0) ? lvi.ImageIndex : -1;

            if (!bGrowSelection)
            {
                SelectNone();
            }

            // TODO: Fiddler supported a "Toggle" mode where if you clicked a value that was already selected,
            // it would unselect all of the matches. That seems both obscure and complicated (since the a given
            // item could match multiple criteria). For now, we will just support "Grow" mode (Ctrl+Alt) and "Replace" mode (Alt).

            CApp.UI.actSelectExchangesMatchingCriteria((oS) =>
            {
                ListViewItem lviToTest = oS.ViewItem;
                if (lviToTest == null) return false;
                if (bGrowSelection & lviToTest.Selected) return true;
                if (lviToTest.SubItems.Count <= ixColumn) return false;
                if (iIconIndex >= 0) return lviToTest.ImageIndex == iIconIndex;
                return String.Equals(lviToTest.SubItems[ixColumn].Text ?? string.Empty, sFindText);
            }, bClearSelectionFirst: !bGrowSelection);

            var sColTitle = Columns[ixColumn].Text ?? $"Col#{ixColumn}";
            CApp.UI.SetStatusText($"Selected {this.SelectedCount} Exchanges where '{sColTitle}'='{sFindText}'.");
        }

        /// <summary>
        /// Gets all of the *visible* Exchanges.
        /// </summary>
        public Exchange[] GetAllVisibleExchanges()
        {
            int iCount = Items.Count;
            Exchange[] arrExchanges = new Exchange[iCount];
            for (int ix = 0; ix < iCount; ++ix)
            {
                arrExchanges[ix] = Items[ix].Tag as Exchange;
            }
            return arrExchanges;
        }

        public Exchange[] GetSelectedExchanges()
        {
            int iSelCount = SelectedCount;
            Exchange[] arrExchanges = new Exchange[iSelCount];
            for (int ix = 0; ix < iSelCount; ++ix)
            {
                arrExchanges[ix] = SelectedItems[ix].Tag as Exchange;
            }
            return arrExchanges;
        }
        public ListViewItem[] UnselectedItems
        {
            get
            {
                var result = new List<ListViewItem>(Items.Count - SelectedCount);
                foreach (ListViewItem item in Items)
                {
                    if (!item.Selected) result.Add(item);
                }
                return result.ToArray();
            }
        }

        /// <summary>
        /// Returns the number of visible **and pending** Exchanges in the list. Pending Exchanges
        /// will appear within the next hundred milliseconds or so.
        /// </summary>
        public int TotalCount
        {
            get
            {
                int i = this.Items.Count;
                lock (qPendingLVI)
                {
                    i += qPendingLVI.Count;
                }
                return i;
            }
        }

        public int PendingCount
        {
            get
            {
                lock (qPendingLVI)
                {
                    return qPendingLVI.Count;
                }
            }
        }

        // TODO: I *think* what I really want to do is keep a simple boolean flag that tracks
        // whether the user has scrolled up at all (clearing that flag if they scroll down to the bottom).
        // That way, scrolling up becomes a simple "Don't keep autoscrolling" flag and we don't need to worry
        // about the minutia of painting, delayed additions, etc.
        public bool IsScrolledToBottom()
        {
            if (Items.Count == 0) return true;
            if (!IsHandleCreated) return false;

            /* TODO: Decide what best approach is: using TopItem+CountPerPage, or by using GetScrollInfo
             * https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getscrollinfo
             * 
             ListViewItem topItem = TopItem;
             if (null == topItem) return true;
             // Issue: We could probably cache this until the control resizes.
             int itemsPerPage = Win32ListViewAPI.SendMessage(Handle, Win32ListViewAPI.LVM_GETCOUNTPERPAGE, IntPtr.Zero, IntPtr.Zero).ToInt32();
             return topItem.Index + itemsPerPage >= Items.Count /* -2 (tolerance) */
            return Win32UI.IsScrolledToBottom(this);
        }

        internal bool IsDraggingExchanges { get; private set; }

        private void ExchangeListView_ItemDrag(object sender, ItemDragEventArgs e)
        {
            var XC = GetSelectedExchanges();
            DataObject dragData;
            try
            {
                dragData = ExchangeFileDrop.CreateDataObject(XC, System.IO.Path.GetTempPath(),
                    ex => CApp.ReportException(ex, "Preparing response files for drop failed"));
            }
            catch (Exception ex)
            {
                CApp.ReportException(ex, "Preparing response files for drag failed");
                dragData = new DataObject("Clearinet.Exchange[]", XC);
            }

            RunExchangeDrag(() => DoDragDrop(dragData, DragDropEffects.Copy));
        }

        internal void RunExchangeDrag(Action drag)
        {
            bool wasDragging = IsDraggingExchanges;
            IsDraggingExchanges = true;
            try
            {
                drag();
            }
            finally
            {
                IsDraggingExchanges = wasDragging;
            }
        }

        #region ColumnSorting
        private readonly LVCSorter sorter;

        protected override void OnColumnClick(ColumnClickEventArgs e)
        {
            base.OnColumnClick(e);
            // Toggle sort direction if clicking the same column, otherwise default to Ascending
            if (e.Column == sorter.SortColumn)
            {
                sorter.Order = (sorter.Order == SortOrder.Ascending)
                    ? SortOrder.Descending
                    : SortOrder.Ascending;
            }
            else
            {
                sorter.SortColumn = e.Column;
                sorter.Order = SortOrder.Ascending;
            }

            sorter.SortType = (Columns[e.Column].Tag as ColumnInfo?)?.SortType ?? ColumnSortType.Text;
            SetColumnHeaderSortIcon(sorter.SortColumn, sorter.Order);
            this.Sort();
        }

        private void SetColumnHeaderSortIcon(int columnIndex, SortOrder order)
        {
            // Obtain handle to the internal Header control
            IntPtr hHeader = Win32ListViewAPI.SendMessage(this.Handle, Win32ListViewAPI.LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
            if (hHeader == IntPtr.Zero) return;

            int columnCount = this.Columns.Count;

            for (int i = 0; i < columnCount; i++)
            {
                Win32ListViewAPI.HDITEM item = new Win32ListViewAPI.HDITEM
                {
                    mask = Win32ListViewAPI.HDI_FORMAT
                };

                // Fetch current format flags for the header item
                Win32ListViewAPI.SendMessage(hHeader, Win32ListViewAPI.HDM_GETITEM, new IntPtr(i), ref item);

                if (i == columnIndex)
                {
                    // Clear existing sort flags
                    item.fmt &= ~(Win32ListViewAPI.HDF_SORTUP | Win32ListViewAPI.HDF_SORTDOWN);

                    // Set requested sort flag
                    if (order == SortOrder.Ascending)
                        item.fmt |= Win32ListViewAPI.HDF_SORTUP;
                    else if (order == SortOrder.Descending)
                        item.fmt |= Win32ListViewAPI.HDF_SORTDOWN;
                }
                else
                {
                    // Remove sort arrows from all non-sorted columns
                    item.fmt &= ~(Win32ListViewAPI.HDF_SORTUP | Win32ListViewAPI.HDF_SORTDOWN);
                }

                // Apply updated format flags
                Win32ListViewAPI.SendMessage(hHeader, Win32ListViewAPI.HDM_SETITEM, new IntPtr(i), ref item);
            }
        }
        #endregion ColumnSorting

        internal void SelectAll()
        {
            BeginUpdate();
            foreach (ListViewItem lvi in Items) lvi.Selected = true;
            EndUpdate();
        }
        internal void SelectNone()
        {
            BeginUpdate();
            SelectedItems.Clear();
            EndUpdate();
        }

        /// <summary>
        /// Note: Call this instead of ListView.Items.Clear.
        /// Don't ever call ListView.Clear, as that wipes the columns too.
        /// </summary>
        internal void ClearExchanges()
        {
            BeginUpdate();
            StoreItemsBeforeDeletion(Items);
            this.Items.Clear();
            Exchange.ResetExchangeCounter();
            EndUpdate();
            // NB: Removing an item doesn't fire SelectedIndexChanged, so we need to do it ourselves.
            base.OnSelectedIndexChanged(EventArgs.Empty);
        }

        #region BackForwardButtonSupport
        WeakReference wrActiveItem;
        WeakReference wrPreviousActiveItem;
        internal void UpdateActiveItem()
        {
            wrPreviousActiveItem = wrActiveItem;

            if (SelectedCount == 1)
            {
                wrActiveItem = new WeakReference(SelectedItems[0]);
            }
        }

        /// <summary>
        /// Call this just before the currently selected Exchanges are deleted
        /// </summary>
        internal void RestorePriorActiveItem()
        {
            wrActiveItem = wrPreviousActiveItem;
        }

        /// <summary>
        /// Activate the previously focused item, akin to a browser's back button.
        /// </summary>
        internal void ActivatePreviousItem()
        {
            if (null == wrPreviousActiveItem) return;
            if (!(wrPreviousActiveItem.Target is ListViewItem oLVI)) return;

            SelectedItems.Clear();
            oLVI.Selected = oLVI.Focused = true;
        }
        #endregion BackForwardButtonSupport

        #region UndeleteSupport

        internal bool CanUndelete()
        {
            return ((null != _wrDeletedItems) && _wrDeletedItems.IsAlive);
        }
        private WeakReference _wrDeletedItems = null;
        // Store items to be deleted into a weak reference so that we can undelete them if the user asks.
        private void StoreItemsBeforeDeletion(object items)
        {
            ListViewItem[] arrLVIs = null;

            if (items is ListViewItemCollection lvic)
            {
                arrLVIs = new ListViewItem[lvic.Count];
                lvic.CopyTo(arrLVIs, 0);
            }
            else if (items is SelectedListViewItemCollection slvic)
            {
                arrLVIs = new ListViewItem[slvic.Count];
                slvic.CopyTo(arrLVIs, 0);
            }
            else if (items is ListViewItem[] array)
            {
                arrLVIs = array;
            }

            if (0 == (arrLVIs?.Length ?? 0)) return;
            _wrDeletedItems = new WeakReference(arrLVIs);
        }

        public void UndeleteItems()
        {
            if (null == _wrDeletedItems) { CApp.UI.SetStatusText("No Exchanges could be restored."); return; }

            if (!(_wrDeletedItems.Target is ListViewItem[] arrRestoredLVIs)) { CApp.UI.SetStatusText("No Exchanges could be restored."); return; }
            _wrDeletedItems = null;  // Only undelete once.

            try
            {
                foreach (ListViewItem oLVI in arrRestoredLVIs) oLVI.Selected = false;
                Items.AddRange(arrRestoredLVIs);
                CApp.UI.SetStatusText($"Restored {arrRestoredLVIs.Length} deleted Exchanges");
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Failed to undelete Exchanges");
            }
        }
        #endregion UndeleteSupport

        internal void RemoveSelected()
        {
            int cSelected = SelectedCount;
            if (cSelected < 1) return;

            RestorePriorActiveItem();

            // Are we deleting everything?
            if (cSelected == Items.Count)
            {
                ClearExchanges();
                return;
            }
            StoreItemsBeforeDeletion(SelectedItems);

            BeginUpdate();

            // TODO PERF: The deletion algorithm in the ListView is historically poor.
            // If we're deleting more than a handful and ItemCount > 1000, we might
            // improve performance by getting the SelectedIndicies and removing them
            // in descending order.

            // For small numbers of items, just remove.
            foreach (ListViewItem lvi in SelectedItems)
            {
                lvi.Remove();
            }

            if (this.TotalCount == 0)
            {
                Exchange.ResetExchangeCounter();
            }
            EndUpdate();
        }

        internal void Tail(int iToKeep)
        {
            if (iToKeep >= Items.Count) return;
            if (iToKeep < 1)
            {
                ClearExchanges();
                return;
            }

            int cToDelete = Items.Count - iToKeep;
            var itemsToDelete = new ListViewItem[cToDelete];

            // BUG BUG: This needs to be smarter. It needs to skip Exchanges that are marked or not complete
            // (or at the *very very least* skip any that are paused at breakpoints.
            for (int iX = 0; iX < cToDelete; ++iX)
            {
                itemsToDelete[iX] = Items[iX];
            }
            StoreItemsBeforeDeletion(itemsToDelete);
            BeginUpdate();
            try
            {
                for (int iX = cToDelete - 1; iX >= 0; --iX)
                {
                    Items.RemoveAt(iX);
                }
            }
            finally
            {
                EndUpdate();
            }
        }

        internal void RemoveUnselected()
        {
            int cSelected = SelectedCount;
            int cToDelete = Items.Count - cSelected;
            if (cToDelete == 0) return; // nothing to do.

            if (0 == cSelected)
            {
                ClearExchanges();
                return;
            }

            BeginUpdate();

            // TODO PERF: If ItemCount > 1000 and cSelected > 12 or so, get the
            // list of SelectedIndicies and delete all but them downward.

            StoreItemsBeforeDeletion(UnselectedItems);

            int iX = Items.Count - 1; // Start at the end.
            while (iX >= 0 && (cToDelete > 0))
            {
                if (!Items[iX].Selected)
                {
                    Items.RemoveAt(iX);
                    --cToDelete;
                }
                --iX;
            }

            EndUpdate();
        }

        internal void ConfigureColumn(int ix, ColumnSortType cst)
        {
            if (ix > Columns.Count - 1) { Debug.Assert(false); return; }
            ColumnInfo ci = Columns[ix].Tag as ColumnInfo? ?? new ColumnInfo();
            ci.SortType = cst;
            Columns[ix].Tag = ci;
        }

        #region PublicAPI

        public bool SetColumnOrderAndWidth(string sTitle, int iDisplayIndex, int iWidth)
        {
            ColumnHeader col = GetColumnByTitle(sTitle);
            if (col == null) return false;
            if (iDisplayIndex > -1)
            {
                if (iDisplayIndex >= Columns.Count) iDisplayIndex = Columns.Count - 1;
                col.DisplayIndex = iDisplayIndex;
            }
            if (iWidth > -1) col.Width = iWidth;
            return true;
        }

        public ColumnHeader AddBoundColumn(string sTitle, int iWidth, string sBoundDataField)
        {
            // Clearinet uses column titles as unique identifiers for layout serialization, so if we already have a column
            // of a given title, rename it.
            if (sBoundDataField.OICStartsWith("@request."))
            {
                var sName = sBoundDataField.TrimBefore('.');
                var cst = ColumnSortType.Text;
                if (sTitle.StartsWith("#")) cst = ColumnSortType.Numeric;
                return AddBoundColumn(sTitle, iWidth, cst, (x) => x.RequestHeaders?[sName]);
            }
            else if (sBoundDataField.OICStartsWith("@response."))
            {
                var sName = sBoundDataField.TrimBefore('.');
                var cst = ColumnSortType.Text;
                if (sTitle.StartsWith("#")) cst = ColumnSortType.Numeric;
                return AddBoundColumn(sTitle, iWidth, cst, (x) => x.ResponseHeaders?[sName]);

            }
            else if (sBoundDataField.OICStartsWith("@timers."))
            {
                var sName = sBoundDataField.TrimBefore('.');
                Func<Exchange, string> getTimerValue = ExchangeTimers.TimerGetters[sName];
                ColumnSortType cst = ColumnSortType.DateTime;
                // Some of the timers are milliseconds rather than timestamps.
                if (sName.OICEqualsAny("TCPConnect", "HTTPSHandshake", "DNS", "GatewayDetermination",
                    "DownloadMS", "TTFB", "TTLB", "ServerThinkTime", "ElapsedMS")) cst = ColumnSortType.Numeric;
                return AddBoundColumn(sTitle, iWidth, cst, getTimerValue);
            }
            else if (sBoundDataField.OICStartsWith("@calc."))
            {
                var sName = sBoundDataField.TrimBefore('.');
                Func<Exchange, string> getValue = ExchangeCalculators.Funcs[sName];
                ColumnSortType cst = ColumnSortType.Text;
                if (sName.OICEndsWithAny("Size", "MS", "Savings", "%") ||
                    sName.OICEqualsAny("PixelCount", "Bytes/Pixel", "AspectRatio")) cst = ColumnSortType.Numeric;

                return AddBoundColumn(sTitle, iWidth, cst, getValue);
            }

            // If there's no @-prefix, then the string is treated as the name of an Exchange flag.
            return AddBoundColumn(sTitle, iWidth,
                                  sTitle.StartsWith("#") ? ColumnSortType.Numeric : ColumnSortType.Text,
                                  (x) => x[sBoundDataField]);
        }

        /// <summary>
        /// Adds a column the user asked for (the "Add columns..." dialog or QuickExec "cols add"). Unlike columns added by
        /// scripts, which recreate columns on every start, these are saved by GetUserColumns and restored by ApplyUserColumns.
        /// </summary>
        internal ColumnHeader AddUserColumn(string sTitle, int iWidth, string sBoundDataField)
        {
            ColumnHeader column = AddBoundColumn(sTitle, iWidth, sBoundDataField);
            ColumnInfo ci = (ColumnInfo)column.Tag;
            ci.UserDataField = sBoundDataField;
            column.Tag = ci;
            return column;
        }

        /// <summary>
        /// Serializes user-added columns as "title~field" entries separated by "§".
        /// Column order and width are kept separately by GetColumnLayout.
        /// </summary>
        internal string GetUserColumns()
        {
            var entries = new List<string>();
            foreach (ColumnHeader column in Columns)
            {
                if (column.Tag is ColumnInfo ci && ci.UserDataField != null)
                {
                    entries.Add($"{column.Text}~{ci.UserDataField}");
                }
            }
            return string.Join("§", entries);
        }

        /// <summary>
        /// Recreates columns saved by GetUserColumns. Call before ApplyColumnLayout so their positions are restored too.
        /// </summary>
        internal void ApplyUserColumns(string sColumns)
        {
            if (!sColumns.HasText()) return;
            foreach (string entry in sColumns.Split(new[] { '§' }, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    string[] parts = entry.Split('~');
                    if (parts.Length != 2) continue;
                    string sTitle = parts[0];
                    string sField = parts[1];
                    if (!sTitle.HasText() || !sField.HasText()) continue;
                    AddUserColumn(sTitle, 60 /* Width, likely to be overwritten in a moment*/, sField);
                }
                catch (Exception eX)
                {
                    CApp.Log.Log($"!Couldn't recreate saved column '{entry}': {eX.Message}");
                }
            }
        }

        public ColumnHeader AddBoundColumn(string sTitle, int iWidth, ColumnSortType columnSortType, Func<Exchange, string> columnProvider)
        {
            // Clearinet uses column titles as unique identifiers for layout serialization, so if we already have a column
            // of a given title, rename it.
            while (GetColumnByTitle(sTitle) != null)
            {
                sTitle = $"{sTitle}.bis";
            }

            // By default, let's right-align numeric columns.
            ColumnHeader newCol = this.Columns.Add(sTitle, iWidth,
                columnSortType == ColumnSortType.Numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left);

            ColumnInfo ci = new ColumnInfo
            {
                SortType = columnSortType,
                Provider = columnProvider
            };
            newCol.Tag = ci;

            // Fill in the values for this column for all existing Exchanges.
            foreach (ListViewItem item in Items)
            {
                while (item.SubItems.Count < Columns.Count) item.SubItems.Add(string.Empty);
                item.SubItems[newCol.Index].Text = item.Tag is Exchange exchange
                    ? ComputeColumn(newCol.Index, exchange) : string.Empty;
            }
            return newCol;
        }

        public bool RemoveBoundColumn(string sTitle)
        {
            ColumnHeader column = this.GetColumnByTitle(sTitle);
            if (null == column) return false;
            return RemoveBoundColumn(column);
        }

        public bool RemoveBoundColumn(ColumnHeader column)
        {
            int index = Columns.IndexOf(column);
            if (index < 0) return false;

            BeginUpdate();
            try
            {
                Columns.Remove(column);
                foreach (ListViewItem item in Items)
                {
                    if (index < item.SubItems.Count) item.SubItems.RemoveAt(index);
                }
                column.Tag = null;
                column.Dispose();

                if (sorter.SortColumn == index)
                {
                    sorter.SortColumn = 0;
                    sorter.SortType = Columns.Count > 0
                        ? (Columns[0].Tag as ColumnInfo?)?.SortType ?? ColumnSortType.Numeric
                        : ColumnSortType.Text;
                    sorter.Order = Columns.Count > 0 ? SortOrder.Ascending : SortOrder.None;
                }
                else if (sorter.SortColumn > index)
                {
                    --sorter.SortColumn;
                }
                SetColumnHeaderSortIcon(sorter.SortColumn, sorter.Order);
                Sort();
            }
            finally
            {
                EndUpdate();
            }
            return true;
        }
        #endregion

        internal string ComputeColumn(int i, Exchange x)
        {
            try
            {
                if (Columns[i].Tag is ColumnInfo ci && ci.Provider != null)
                {
                    return ci.Provider(x);
                }
            }
            catch (Exception eX)
            {
                CApp.Log.LogFormat($"Failed to compute column {i} data for Exchange {x.id} due to {eX.Message}");
            }
            return string.Empty;
        }

        public void AddExtensionMenuItem(ToolStripMenuItem tsmi)
        {
            // TODO: put the new menu item in the right place rather than just
            // shoving extension commands at the top.
            ContextMenuStrip.Items.Insert(0, tsmi);
        }

        internal void InvertSelection()
        {
            if (InvokeRequired)
            {
                CApp.UIInvokeAsync(() => InvertSelection());
                return;
            }
            CApp.PauseReporting = true;
            BeginUpdate();
            foreach (ListViewItem lvi in Items) lvi.Selected = !lvi.Selected;
            EndUpdate();
            CApp.PauseReporting = false;
        }

        /// <summary>
        /// Returns a serializable string of the columns (Title/Width) in display order.
        /// We use ~ and § as delimiters because we need characters unlikely to appear in titles.
        /// </summary>
        internal string GetColumnLayout()
        {
            string[] arrColumnsInDisplayOrder = new string[Columns.Count];
            for (int ix = 0; ix < Columns.Count; ++ix)
            {
                ColumnHeader col = Columns[ix];
                arrColumnsInDisplayOrder[col.DisplayIndex] = $"{col.Text}~{col.Width}";
            }
            return string.Join("§", arrColumnsInDisplayOrder);
        }

        internal void ApplyColumnLayout(string sLayout)
        {
            try
            {
                if (!sLayout.HasText()) return;
                string[] arrColumns = sLayout.Split(new[] { '§' }, StringSplitOptions.RemoveEmptyEntries);
                var i = 0;
                foreach (var colLayout in arrColumns)
                {
                    string[] arrParts = colLayout.Split(new[] { '~' }, StringSplitOptions.RemoveEmptyEntries);
                    if (arrParts.Length != 2) continue;
                    string sTitle = arrParts[0];
                    ColumnHeader col = GetColumnByTitle(sTitle);
                    if (col == null) continue;

                    // If we accidentally end up with more columns in the serialized layout than we
                    // have in the ListView, just ignore the extra ones.
                    if (i < Columns.Count)
                    {
                        col.DisplayIndex = i++;
                    }

                    if (!int.TryParse(arrParts[1], out int iWidth)) continue;
                    col.Width = iWidth;
                }
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Failed to apply column layout");
            }
        }

        internal ColumnHeader GetColumnByTitle(string sTitle)
        {
            foreach (ColumnHeader col in Columns)
            {
                if (String.Equals(col.Text, sTitle, StringComparison.OrdinalIgnoreCase)) return col;
            }
            return null;
        }

        /*
         * TODO: Once we have a working DarkMode, we probably need
         * to do work here.*/
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
        }
    }

    /// <summary>
    /// Custom IComparer to handle column-based sorting (Numeric vs String).
    /// </summary>
    internal sealed class LVCSorter : IComparer
    {
        internal int SortColumn { get; set; } = 0;
        internal SortOrder Order { get; set; } = SortOrder.None;

        private ColumnSortType _sortType = ColumnSortType.Text;

        internal ColumnSortType SortType { get => _sortType; set => _sortType = value; }

        public int Compare(object x, object y)
        {
            if (Order == SortOrder.None)
                return 0;

            var itemX = (ListViewItem)x;
            var itemY = (ListViewItem)y;

            // Retrieve subitem text defensively
            string textX = itemX.SubItems.Count > SortColumn ? itemX.SubItems[SortColumn].Text : string.Empty;
            string textY = itemY.SubItems.Count > SortColumn ? itemY.SubItems[SortColumn].Text : string.Empty;

            int compareResult;

            switch (_sortType)
            {
                // ISSUE: Does this support NumberStyles.AllowThousands | NumberStyles.AllowLeadingSign? 
                // What about trailing % symbols?
                // For 0.1.4 switched from decimal to double because it's afaster?
                case ColumnSortType.Numeric:
                    if (double.TryParse(textX, out double numX) && double.TryParse(textY, out double numY))
                    {
                        compareResult = numX.CompareTo(numY);
                    }
                    else
                    {
                        compareResult = string.Compare(textX, textY, StringComparison.OrdinalIgnoreCase);
                    }
                    break;
                case ColumnSortType.DateTime:
                    if (DateTime.TryParse(textX, out DateTime dtX) && DateTime.TryParse(textY, out DateTime dtY))
                    {
                        compareResult = dtX.CompareTo(dtY);
                    }
                    else
                    {
                        compareResult = string.Compare(textX, textY, StringComparison.OrdinalIgnoreCase);
                    }
                    break;
                case ColumnSortType.Text:
                default:
                    compareResult = string.Compare(textX, textY, StringComparison.OrdinalIgnoreCase);
                    break;
            }

            // Reverse result for Descending order
            return (Order == SortOrder.Ascending) ? compareResult : -compareResult;
        }
    } // end of LVCSorter
}