using System;

namespace Clearinet
{
    partial class frmViewer
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            System.Windows.Forms.ToolStripSeparator miViewSplitter3;
            System.Windows.Forms.ToolStripSeparator miViewSplitter2;
            System.Windows.Forms.ToolStripSeparator miFileSplit1;
            System.Windows.Forms.ToolStripSeparator miFileSplit2;
            System.Windows.Forms.ToolStripSeparator miFileSplit3;
            System.Windows.Forms.ToolStripSeparator miEditSplitter1;
            System.Windows.Forms.ToolStripSeparator miEditMarkSplit1;
            System.Windows.Forms.ToolStripSeparator miEditSplitter2;
            System.Windows.Forms.ToolStripSeparator miToolsSplitter1;
            System.Windows.Forms.ToolStripSeparator miViewSplitter1;
            System.Windows.Forms.ToolStripSeparator miHelpSplitter1;
            System.Windows.Forms.ToolStripSeparator tsmiFileSaveSplitter1;
            System.Windows.Forms.ToolStripSeparator miInspectorSplitter;
            System.Windows.Forms.ToolStripMenuItem notYetLoadedToolStripMenuItem;
            System.Windows.Forms.ToolStripSeparator tssRemoveSplit1;
            System.Windows.Forms.ToolStripSeparator tssRemoveSplit2;
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(frmViewer));
            this.mnuMain = new System.Windows.Forms.MenuStrip();
            this.miFile = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileAttach = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileNewViewer = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileLoadSAZ = new System.Windows.Forms.ToolStripMenuItem();
            this.mnuFileMRU = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileSave = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileSaveSAZ = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileSaveSelected = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileSaveSelectedSAZ = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileSaveRequest = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileSaveRequestFull = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileSaveRequestBody = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileSaveResponse = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileSaveResponseFull = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileSaveResponseBody = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileImport = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileExport = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileExportAll = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileExportSelected = new System.Windows.Forms.ToolStripMenuItem();
            this.miFileExit = new System.Windows.Forms.ToolStripMenuItem();
            this.miEdit = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditCopy = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditCopyURL = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditCopyCurl = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditCopyPowerShell = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditCopyFetch = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStripMenuItem8 = new System.Windows.Forms.ToolStripSeparator();
            this.miEditCopyResponseDataURI = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStripMenuItem2 = new System.Windows.Forms.ToolStripSeparator();
            this.miEditCopyExchange = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditCopyHeaders = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditCopyForAI = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditCopyTerseSummary = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditCopySummary = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditPasteAsExchanges = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditRemove = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditRemoveSelected = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditRemoveUnselected = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditRemoveAll = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditUndelete = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditSelectAll = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditUnlock = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditMark = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditMarkStrikeout = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditMarkRed = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditMarkBlue = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditMarkGreen = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditMarkGold = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditMarkUnmark = new System.Windows.Forms.ToolStripMenuItem();
            this.miEditFind = new System.Windows.Forms.ToolStripMenuItem();
            this.miRules = new System.Windows.Forms.ToolStripMenuItem();
            this.miRulesCustomize = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiRulesSplit1 = new System.Windows.Forms.ToolStripSeparator();
            this.miRulesRequireAuth = new System.Windows.Forms.ToolStripMenuItem();
            this.miRulesAutoDecode = new System.Windows.Forms.ToolStripMenuItem();
            this.miRulesHideCONNECTs = new System.Windows.Forms.ToolStripMenuItem();
            this.miRulesHideImages = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiRulesSplit2 = new System.Windows.Forms.ToolStripSeparator();
            this.miRulesHosts = new System.Windows.Forms.ToolStripMenuItem();
            this.miTools = new System.Windows.Forms.ToolStripMenuItem();
            this.miToolsOptions = new System.Windows.Forms.ToolStripMenuItem();
            this.miTextWizard = new System.Windows.Forms.ToolStripMenuItem();
            this.miView = new System.Windows.Forms.ToolStripMenuItem();
            this.miViewStayOnTop = new System.Windows.Forms.ToolStripMenuItem();
            this.miViewMinimize = new System.Windows.Forms.ToolStripMenuItem();
            this.miViewStatistics = new System.Windows.Forms.ToolStripMenuItem();
            this.miViewInspectors = new System.Windows.Forms.ToolStripMenuItem();
            this.miViewComposer = new System.Windows.Forms.ToolStripMenuItem();
            this.miViewTabs = new System.Windows.Forms.ToolStripMenuItem();
            this.miViewTabsAboutConfig = new System.Windows.Forms.ToolStripMenuItem();
            this.miViewAutoScroll = new System.Windows.Forms.ToolStripMenuItem();
            this.miViewSquish = new System.Windows.Forms.ToolStripMenuItem();
            this.miViewRefresh = new System.Windows.Forms.ToolStripMenuItem();
            this.miHelp = new System.Windows.Forms.ToolStripMenuItem();
            this.miHelpViewHelp = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStripMenuItem1 = new System.Windows.Forms.ToolStripSeparator();
            this.miHelpDiscuss = new System.Windows.Forms.ToolStripMenuItem();
            this.miHelpBug = new System.Windows.Forms.ToolStripMenuItem();
            this.miHelpCheckForUpdates = new System.Windows.Forms.ToolStripMenuItem();
            this.miHelpAbout = new System.Windows.Forms.ToolStripMenuItem();
            this.ssStatus = new System.Windows.Forms.StatusStrip();
            this.tssbCapture = new System.Windows.Forms.ToolStripSplitButton();
            this.tsmiCaptureAll = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiCaptureBrowsers = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiCaptureNonBrowser = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiCaptureNone = new System.Windows.Forms.ToolStripMenuItem();
            this.tslSelCount = new System.Windows.Forms.ToolStripStatusLabel();
            this.tslMemory = new System.Windows.Forms.ToolStripStatusLabel();
            this.tslInfo = new System.Windows.Forms.ToolStripStatusLabel();
            this.tsToolbar = new System.Windows.Forms.ToolStrip();
            this.tsmiNameViewer = new System.Windows.Forms.ToolStripButton();
            this.tsbComment = new System.Windows.Forms.ToolStripButton();
            this.tsbDecompress = new System.Windows.Forms.ToolStripButton();
            this.tsddbRemove = new System.Windows.Forms.ToolStripDropDownButton();
            this.tsmiRemoveAll = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiRemoveConnects = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiRemoveImages = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiRemoveDuplicateResponseBodies = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiNon200Response = new System.Windows.Forms.ToolStripMenuItem();
            this.tsddbKeepOnly = new System.Windows.Forms.ToolStripDropDownButton();
            this.tsbScreenshot = new System.Windows.Forms.ToolStripButton();
            this.tsbStopwatch = new System.Windows.Forms.ToolStripButton();
            this.tssBeforeExt = new System.Windows.Forms.ToolStripSeparator();
            this.tssAfterExt = new System.Windows.Forms.ToolStripSeparator();
            this.tstxtLookup = new System.Windows.Forms.ToolStripTextBox();
            this.tslVersion = new System.Windows.Forms.ToolStripLabel();
            this.pnlTopGoldbar = new System.Windows.Forms.Panel();
            this.lblTodo = new System.Windows.Forms.Label();
            this.pnlLeft = new System.Windows.Forms.Panel();
            this.lvExchanges = new Clearinet.ExchangeListView();
            this.colID = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.colResult = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.colMethod = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.colScheme = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.colHost = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.colPath = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.colResponseSize = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.colMediaType = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.colProcess = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.colComments = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
            this.mnuExchange = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.mnuExchangeCopy = new System.Windows.Forms.ToolStripMenuItem();
            this.miExchangeCopyUrl = new System.Windows.Forms.ToolStripMenuItem();
            this.miExchangeCopyHeaders = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStripMenuItem6 = new System.Windows.Forms.ToolStripSeparator();
            this.miExchangeCopyColumn = new System.Windows.Forms.ToolStripMenuItem();
            this.miExchangeReplay = new System.Windows.Forms.ToolStripMenuItem();
            this.miReplayReplay = new System.Windows.Forms.ToolStripMenuItem();
            this.miReplayUnconditionally = new System.Windows.Forms.ToolStripMenuItem();
            this.miReplayWithBreakpoint = new System.Windows.Forms.ToolStripMenuItem();
            this.miReplayWithComposer = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStripMenuItem4 = new System.Windows.Forms.ToolStripSeparator();
            this.miExchangeReplayBrowser = new System.Windows.Forms.ToolStripMenuItem();
            this.miExchangeSelect = new System.Windows.Forms.ToolStripMenuItem();
            this.miExchangeSelectDuplicates = new System.Windows.Forms.ToolStripMenuItem();
            this.miExchangeSelectMatchingColumn = new System.Windows.Forms.ToolStripMenuItem();
            this.miExchangeDiffer = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStripMenuItem3 = new System.Windows.Forms.ToolStripSeparator();
            this.miExchangeInsertSplitter = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStripMenuItem5 = new System.Windows.Forms.ToolStripSeparator();
            this.miExchangeProperties = new System.Windows.Forms.ToolStripMenuItem();
            this.pnlLeftBottom = new System.Windows.Forms.Panel();
            this.txtQuickExec = new Clearinet.QuickExecBox();
            this.pnlMain = new System.Windows.Forms.Panel();
            this.tabsViews = new System.Windows.Forms.TabControl();
            this.pageStatistics = new System.Windows.Forms.TabPage();
            this.rtbStatistics = new Clearinet.RichTextBoxV5();
            this.pageInspectors = new System.Windows.Forms.TabPage();
            this.tabsResponse = new System.Windows.Forms.TabControl();
            this.mnuInspectors = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.miInspectorScreenshot = new System.Windows.Forms.ToolStripMenuItem();
            this.miInspectorAbout = new System.Windows.Forms.ToolStripMenuItem();
            this.pnlTamper = new System.Windows.Forms.Panel();
            this.btnBreakAtResponse = new System.Windows.Forms.Button();
            this.lblBreakpointed = new System.Windows.Forms.Label();
            this.btnRunToComplete = new System.Windows.Forms.Button();
            this.splitRequestResponse = new System.Windows.Forms.Splitter();
            this.tabsRequest = new System.Windows.Forms.TabControl();
            this.pageEncore = new System.Windows.Forms.TabPage();
            this.pageComposer = new System.Windows.Forms.TabPage();
            this.pageLog = new System.Windows.Forms.TabPage();
            this.rtbLog = new System.Windows.Forms.RichTextBox();
            this.txtLogSearch = new System.Windows.Forms.TextBox();
            this.imglistIcons = new System.Windows.Forms.ImageList(this.components);
            this.splitterMain = new System.Windows.Forms.Splitter();
            this.tsbBrowse = new System.Windows.Forms.ToolStripSplitButton();
            this.tsbBrowseChrome = new System.Windows.Forms.ToolStripMenuItem();
            this.tsbBrowseFirefox = new System.Windows.Forms.ToolStripMenuItem();
            this.tsbBrowseEdge = new System.Windows.Forms.ToolStripMenuItem();
            miViewSplitter3 = new System.Windows.Forms.ToolStripSeparator();
            miViewSplitter2 = new System.Windows.Forms.ToolStripSeparator();
            miFileSplit1 = new System.Windows.Forms.ToolStripSeparator();
            miFileSplit2 = new System.Windows.Forms.ToolStripSeparator();
            miFileSplit3 = new System.Windows.Forms.ToolStripSeparator();
            miEditSplitter1 = new System.Windows.Forms.ToolStripSeparator();
            miEditMarkSplit1 = new System.Windows.Forms.ToolStripSeparator();
            miEditSplitter2 = new System.Windows.Forms.ToolStripSeparator();
            miToolsSplitter1 = new System.Windows.Forms.ToolStripSeparator();
            miViewSplitter1 = new System.Windows.Forms.ToolStripSeparator();
            miHelpSplitter1 = new System.Windows.Forms.ToolStripSeparator();
            tsmiFileSaveSplitter1 = new System.Windows.Forms.ToolStripSeparator();
            miInspectorSplitter = new System.Windows.Forms.ToolStripSeparator();
            notYetLoadedToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            tssRemoveSplit1 = new System.Windows.Forms.ToolStripSeparator();
            tssRemoveSplit2 = new System.Windows.Forms.ToolStripSeparator();
            this.mnuMain.SuspendLayout();
            this.ssStatus.SuspendLayout();
            this.tsToolbar.SuspendLayout();
            this.pnlTopGoldbar.SuspendLayout();
            this.pnlLeft.SuspendLayout();
            this.mnuExchange.SuspendLayout();
            this.pnlMain.SuspendLayout();
            this.tabsViews.SuspendLayout();
            this.pageStatistics.SuspendLayout();
            this.pageInspectors.SuspendLayout();
            this.mnuInspectors.SuspendLayout();
            this.pnlTamper.SuspendLayout();
            this.pageLog.SuspendLayout();
            this.SuspendLayout();
            // 
            // miViewSplitter3
            // 
            miViewSplitter3.Name = "miViewSplitter3";
            miViewSplitter3.Size = new System.Drawing.Size(221, 6);
            // 
            // miViewSplitter2
            // 
            miViewSplitter2.Name = "miViewSplitter2";
            miViewSplitter2.Size = new System.Drawing.Size(221, 6);
            // 
            // miFileSplit1
            // 
            miFileSplit1.Name = "miFileSplit1";
            miFileSplit1.Size = new System.Drawing.Size(212, 6);
            // 
            // miFileSplit2
            // 
            miFileSplit2.Name = "miFileSplit2";
            miFileSplit2.Size = new System.Drawing.Size(212, 6);
            // 
            // miFileSplit3
            // 
            miFileSplit3.Name = "miFileSplit3";
            miFileSplit3.Size = new System.Drawing.Size(212, 6);
            // 
            // miEditSplitter1
            // 
            miEditSplitter1.Name = "miEditSplitter1";
            miEditSplitter1.Size = new System.Drawing.Size(205, 6);
            // 
            // miEditMarkSplit1
            // 
            miEditMarkSplit1.Name = "miEditMarkSplit1";
            miEditMarkSplit1.Size = new System.Drawing.Size(124, 6);
            // 
            // miEditSplitter2
            // 
            miEditSplitter2.Name = "miEditSplitter2";
            miEditSplitter2.Size = new System.Drawing.Size(205, 6);
            // 
            // miToolsSplitter1
            // 
            miToolsSplitter1.Name = "miToolsSplitter1";
            miToolsSplitter1.Size = new System.Drawing.Size(202, 6);
            // 
            // miViewSplitter1
            // 
            miViewSplitter1.Name = "miViewSplitter1";
            miViewSplitter1.Size = new System.Drawing.Size(221, 6);
            // 
            // miHelpSplitter1
            // 
            miHelpSplitter1.Name = "miHelpSplitter1";
            miHelpSplitter1.Size = new System.Drawing.Size(181, 6);
            // 
            // tsmiFileSaveSplitter1
            // 
            tsmiFileSaveSplitter1.Name = "tsmiFileSaveSplitter1";
            tsmiFileSaveSplitter1.Size = new System.Drawing.Size(187, 6);
            // 
            // miInspectorSplitter
            // 
            miInspectorSplitter.Name = "miInspectorSplitter";
            miInspectorSplitter.Size = new System.Drawing.Size(137, 6);
            // 
            // notYetLoadedToolStripMenuItem
            // 
            notYetLoadedToolStripMenuItem.Name = "notYetLoadedToolStripMenuItem";
            notYetLoadedToolStripMenuItem.Size = new System.Drawing.Size(169, 22);
            notYetLoadedToolStripMenuItem.Text = "(not yet loaded)";
            // 
            // tssRemoveSplit1
            // 
            tssRemoveSplit1.Name = "tssRemoveSplit1";
            tssRemoveSplit1.Size = new System.Drawing.Size(231, 6);
            // 
            // tssRemoveSplit2
            // 
            tssRemoveSplit2.Name = "tssRemoveSplit2";
            tssRemoveSplit2.Size = new System.Drawing.Size(231, 6);
            // 
            // mnuMain
            // 
            this.mnuMain.ImageScalingSize = new System.Drawing.Size(20, 20);
            this.mnuMain.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miFile,
            this.miEdit,
            this.miRules,
            this.miTools,
            this.miView,
            this.miHelp});
            this.mnuMain.Location = new System.Drawing.Point(0, 0);
            this.mnuMain.Name = "mnuMain";
            this.mnuMain.Padding = new System.Windows.Forms.Padding(8, 3, 0, 3);
            this.mnuMain.Size = new System.Drawing.Size(1043, 27);
            this.mnuMain.TabIndex = 0;
            this.mnuMain.Text = "mnuMain";
            // 
            // miFile
            // 
            this.miFile.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miFileAttach,
            miFileSplit1,
            this.miFileNewViewer,
            this.miFileLoadSAZ,
            this.mnuFileMRU,
            this.miFileSave,
            miFileSplit2,
            this.miFileImport,
            this.miFileExport,
            miFileSplit3,
            this.miFileExit});
            this.miFile.Name = "miFile";
            this.miFile.Size = new System.Drawing.Size(39, 21);
            this.miFile.Text = "&File";
            this.miFile.DropDownOpening += new System.EventHandler(this.miFile_DropDownOpening);
            // 
            // miFileAttach
            // 
            this.miFileAttach.Name = "miFileAttach";
            this.miFileAttach.ShortcutKeys = System.Windows.Forms.Keys.F12;
            this.miFileAttach.Size = new System.Drawing.Size(215, 22);
            this.miFileAttach.Text = "&Capture Exchanges";
            this.miFileAttach.ToolTipText = "Should Clearinet tell the OS to send it network traffic?";
            this.miFileAttach.Click += new System.EventHandler(this.miFileAttach_Click);
            // 
            // miFileNewViewer
            // 
            this.miFileNewViewer.Name = "miFileNewViewer";
            this.miFileNewViewer.Size = new System.Drawing.Size(215, 22);
            this.miFileNewViewer.Text = "&New Viewer";
            this.miFileNewViewer.ToolTipText = "Spawn a new Viewer-mode instance";
            this.miFileNewViewer.Click += new System.EventHandler(this.miFileNewViewer_Click);
            // 
            // miFileLoadSAZ
            // 
            this.miFileLoadSAZ.Name = "miFileLoadSAZ";
            this.miFileLoadSAZ.Size = new System.Drawing.Size(215, 22);
            this.miFileLoadSAZ.Text = "L&oad Archive...";
            this.miFileLoadSAZ.Click += new System.EventHandler(this.miFileLoadSAZ_Click);
            // 
            // mnuFileMRU
            // 
            this.mnuFileMRU.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            notYetLoadedToolStripMenuItem});
            this.mnuFileMRU.Name = "mnuFileMRU";
            this.mnuFileMRU.Size = new System.Drawing.Size(215, 22);
            this.mnuFileMRU.Text = "&Recent Archives";
            this.mnuFileMRU.DropDownOpening += new System.EventHandler(this.mnuFileMRU_DropDownOpening);
            // 
            // miFileSave
            // 
            this.miFileSave.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miFileSaveSAZ,
            tsmiFileSaveSplitter1,
            this.miFileSaveSelected,
            this.miFileSaveRequest,
            this.miFileSaveResponse});
            this.miFileSave.Name = "miFileSave";
            this.miFileSave.Size = new System.Drawing.Size(215, 22);
            this.miFileSave.Text = "&Save";
            // 
            // miFileSaveSAZ
            // 
            this.miFileSaveSAZ.Name = "miFileSaveSAZ";
            this.miFileSaveSAZ.Size = new System.Drawing.Size(190, 22);
            this.miFileSaveSAZ.Text = "&All Exchanges...";
            this.miFileSaveSAZ.Click += new System.EventHandler(this.miFileSaveSAZ_Click);
            // 
            // miFileSaveSelected
            // 
            this.miFileSaveSelected.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miFileSaveSelectedSAZ});
            this.miFileSaveSelected.Name = "miFileSaveSelected";
            this.miFileSaveSelected.Size = new System.Drawing.Size(190, 22);
            this.miFileSaveSelected.Text = "&Selected Exchanges";
            // 
            // miFileSaveSelectedSAZ
            // 
            this.miFileSaveSelectedSAZ.Name = "miFileSaveSelectedSAZ";
            this.miFileSaveSelectedSAZ.Size = new System.Drawing.Size(150, 22);
            this.miFileSaveSelectedSAZ.Text = "in &ArchiveZip";
            this.miFileSaveSelectedSAZ.Click += new System.EventHandler(this.miFileSaveSelectedSAZ_Click);
            // 
            // miFileSaveRequest
            // 
            this.miFileSaveRequest.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miFileSaveRequestFull,
            this.miFileSaveRequestBody});
            this.miFileSaveRequest.Name = "miFileSaveRequest";
            this.miFileSaveRequest.Size = new System.Drawing.Size(190, 22);
            this.miFileSaveRequest.Text = "&Request";
            // 
            // miFileSaveRequestFull
            // 
            this.miFileSaveRequestFull.Name = "miFileSaveRequestFull";
            this.miFileSaveRequestFull.Size = new System.Drawing.Size(160, 22);
            this.miFileSaveRequestFull.Text = "&Entire Request";
            this.miFileSaveRequestFull.Click += new System.EventHandler(this.miFileSaveRequestFull_Click);
            // 
            // miFileSaveRequestBody
            // 
            this.miFileSaveRequestBody.Name = "miFileSaveRequestBody";
            this.miFileSaveRequestBody.Size = new System.Drawing.Size(160, 22);
            this.miFileSaveRequestBody.Text = "Request &Body";
            this.miFileSaveRequestBody.Click += new System.EventHandler(this.miFileSaveRequestBody_Click);
            // 
            // miFileSaveResponse
            // 
            this.miFileSaveResponse.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miFileSaveResponseFull,
            this.miFileSaveResponseBody});
            this.miFileSaveResponse.Name = "miFileSaveResponse";
            this.miFileSaveResponse.Size = new System.Drawing.Size(190, 22);
            this.miFileSaveResponse.Text = "R&esponse";
            // 
            // miFileSaveResponseFull
            // 
            this.miFileSaveResponseFull.Name = "miFileSaveResponseFull";
            this.miFileSaveResponseFull.Size = new System.Drawing.Size(179, 22);
            this.miFileSaveResponseFull.Text = "&Entire Response...";
            this.miFileSaveResponseFull.Click += new System.EventHandler(this.miFileSaveResponseFull_Click);
            // 
            // miFileSaveResponseBody
            // 
            this.miFileSaveResponseBody.Name = "miFileSaveResponseBody";
            this.miFileSaveResponseBody.Size = new System.Drawing.Size(179, 22);
            this.miFileSaveResponseBody.Text = "Response &Body...";
            this.miFileSaveResponseBody.Click += new System.EventHandler(this.miFileSaveResponseBody_Click);
            // 
            // miFileImport
            // 
            this.miFileImport.Name = "miFileImport";
            this.miFileImport.Size = new System.Drawing.Size(215, 22);
            this.miFileImport.Text = "&Import Exchanges...";
            this.miFileImport.Click += new System.EventHandler(this.miFileImport_Click);
            // 
            // miFileExport
            // 
            this.miFileExport.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miFileExportAll,
            this.miFileExportSelected});
            this.miFileExport.Name = "miFileExport";
            this.miFileExport.Size = new System.Drawing.Size(215, 22);
            this.miFileExport.Text = "&Export Exchanges";
            // 
            // miFileExportAll
            // 
            this.miFileExportAll.Name = "miFileExportAll";
            this.miFileExportAll.Size = new System.Drawing.Size(199, 22);
            this.miFileExportAll.Text = "&All Exchanges...";
            this.miFileExportAll.Click += new System.EventHandler(this.miFileExportAll_Click);
            // 
            // miFileExportSelected
            // 
            this.miFileExportSelected.Name = "miFileExportSelected";
            this.miFileExportSelected.Size = new System.Drawing.Size(199, 22);
            this.miFileExportSelected.Text = "&Selected Exchanges...";
            this.miFileExportSelected.Click += new System.EventHandler(this.miFileExportSelected_Click);
            // 
            // miFileExit
            // 
            this.miFileExit.Name = "miFileExit";
            this.miFileExit.Size = new System.Drawing.Size(215, 22);
            this.miFileExit.Text = "E&xit";
            this.miFileExit.Click += new System.EventHandler(this.miFileExit_Click);
            // 
            // miEdit
            // 
            this.miEdit.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miEditCopy,
            this.miEditPasteAsExchanges,
            this.miEditRemove,
            this.miEditUndelete,
            this.miEditSelectAll,
            miEditSplitter1,
            this.miEditUnlock,
            this.miEditMark,
            miEditSplitter2,
            this.miEditFind});
            this.miEdit.Name = "miEdit";
            this.miEdit.Size = new System.Drawing.Size(42, 21);
            this.miEdit.Text = "&Edit";
            this.miEdit.DropDownOpening += new System.EventHandler(this.miEdit_DropDownOpening);
            // 
            // miEditCopy
            // 
            this.miEditCopy.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miEditCopyURL,
            this.miEditCopyCurl,
            this.miEditCopyPowerShell,
            this.miEditCopyFetch,
            this.toolStripMenuItem8,
            this.miEditCopyResponseDataURI,
            this.toolStripMenuItem2,
            this.miEditCopyExchange,
            this.miEditCopyHeaders,
            this.miEditCopyForAI,
            this.miEditCopyTerseSummary,
            this.miEditCopySummary});
            this.miEditCopy.Name = "miEditCopy";
            this.miEditCopy.Size = new System.Drawing.Size(208, 22);
            this.miEditCopy.Text = "&Copy";
            // 
            // miEditCopyURL
            // 
            this.miEditCopyURL.Name = "miEditCopyURL";
            this.miEditCopyURL.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.U)));
            this.miEditCopyURL.Size = new System.Drawing.Size(218, 22);
            this.miEditCopyURL.Text = "Just &Url";
            this.miEditCopyURL.Click += new System.EventHandler(this.miEditCopyURL_Click);
            // 
            // miEditCopyCurl
            // 
            this.miEditCopyCurl.Name = "miEditCopyCurl";
            this.miEditCopyCurl.Size = new System.Drawing.Size(218, 22);
            this.miEditCopyCurl.Text = "as &CURL command";
            this.miEditCopyCurl.Click += new System.EventHandler(this.miEditCopyCurl_Click);
            // 
            // miEditCopyPowerShell
            // 
            this.miEditCopyPowerShell.Name = "miEditCopyPowerShell";
            this.miEditCopyPowerShell.Size = new System.Drawing.Size(218, 22);
            this.miEditCopyPowerShell.Text = "as &PowerShell command";
            this.miEditCopyPowerShell.Click += new System.EventHandler(this.miEditCopyPowerShell_Click);
            // 
            // miEditCopyFetch
            // 
            this.miEditCopyFetch.Name = "miEditCopyFetch";
            this.miEditCopyFetch.Size = new System.Drawing.Size(218, 22);
            this.miEditCopyFetch.Text = "as &JavaScript fetch()";
            this.miEditCopyFetch.Click += new System.EventHandler(this.miEditCopyFetch_Click);
            // 
            // toolStripMenuItem8
            // 
            this.toolStripMenuItem8.Name = "toolStripMenuItem8";
            this.toolStripMenuItem8.Size = new System.Drawing.Size(215, 6);
            // 
            // miEditCopyResponseDataURI
            // 
            this.miEditCopyResponseDataURI.Name = "miEditCopyResponseDataURI";
            this.miEditCopyResponseDataURI.Size = new System.Drawing.Size(218, 22);
            this.miEditCopyResponseDataURI.Text = "Response &DataURI";
            this.miEditCopyResponseDataURI.Click += new System.EventHandler(this.miEditCopyResponseDataURI_Click);
            // 
            // toolStripMenuItem2
            // 
            this.toolStripMenuItem2.Name = "toolStripMenuItem2";
            this.toolStripMenuItem2.Size = new System.Drawing.Size(215, 6);
            // 
            // miEditCopyExchange
            // 
            this.miEditCopyExchange.Name = "miEditCopyExchange";
            this.miEditCopyExchange.Size = new System.Drawing.Size(218, 22);
            this.miEditCopyExchange.Text = "&Exchange";
            this.miEditCopyExchange.Click += new System.EventHandler(this.miEditCopyExchange_Click);
            // 
            // miEditCopyHeaders
            // 
            this.miEditCopyHeaders.Name = "miEditCopyHeaders";
            this.miEditCopyHeaders.Size = new System.Drawing.Size(218, 22);
            this.miEditCopyHeaders.Text = "&Headers only";
            // 
            // miEditCopyForAI
            // 
            this.miEditCopyForAI.Name = "miEditCopyForAI";
            this.miEditCopyForAI.Size = new System.Drawing.Size(218, 22);
            this.miEditCopyForAI.Text = "For LLM/&AI";
            this.miEditCopyForAI.Click += new System.EventHandler(this.miEditCopyForAI_Click);
            // 
            // miEditCopyTerseSummary
            // 
            this.miEditCopyTerseSummary.Name = "miEditCopyTerseSummary";
            this.miEditCopyTerseSummary.Size = new System.Drawing.Size(218, 22);
            this.miEditCopyTerseSummary.Text = "&Terse Summary";
            this.miEditCopyTerseSummary.Click += new System.EventHandler(this.miEditCopyTerseSummary_Click);
            // 
            // miEditCopySummary
            // 
            this.miEditCopySummary.Name = "miEditCopySummary";
            this.miEditCopySummary.Size = new System.Drawing.Size(218, 22);
            this.miEditCopySummary.Text = "&Full Summary Table";
            this.miEditCopySummary.Click += new System.EventHandler(this.miEditCopySummary_Click);
            // 
            // miEditPasteAsExchanges
            // 
            this.miEditPasteAsExchanges.Name = "miEditPasteAsExchanges";
            this.miEditPasteAsExchanges.Size = new System.Drawing.Size(208, 22);
            this.miEditPasteAsExchanges.Text = "&Paste as Exchanges";
            this.miEditPasteAsExchanges.Click += new System.EventHandler(this.miEditPasteAsExchanges_Click);
            // 
            // miEditRemove
            // 
            this.miEditRemove.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miEditRemoveSelected,
            this.miEditRemoveUnselected,
            this.miEditRemoveAll});
            this.miEditRemove.Name = "miEditRemove";
            this.miEditRemove.Size = new System.Drawing.Size(208, 22);
            this.miEditRemove.Text = "&Remove";
            // 
            // miEditRemoveSelected
            // 
            this.miEditRemoveSelected.Name = "miEditRemoveSelected";
            this.miEditRemoveSelected.Size = new System.Drawing.Size(205, 22);
            this.miEditRemoveSelected.Text = "&Selected Exchanges";
            this.miEditRemoveSelected.Click += new System.EventHandler(this.miEditRemoveSelected_Click);
            // 
            // miEditRemoveUnselected
            // 
            this.miEditRemoveUnselected.Name = "miEditRemoveUnselected";
            this.miEditRemoveUnselected.Size = new System.Drawing.Size(205, 22);
            this.miEditRemoveUnselected.Text = "&Unselected Exchanges";
            this.miEditRemoveUnselected.Click += new System.EventHandler(this.miEditRemoveUnselected_Click);
            // 
            // miEditRemoveAll
            // 
            this.miEditRemoveAll.Name = "miEditRemoveAll";
            this.miEditRemoveAll.Size = new System.Drawing.Size(205, 22);
            this.miEditRemoveAll.Text = "&All Exchanges";
            this.miEditRemoveAll.Click += new System.EventHandler(this.miEditRemoveAll_Click);
            // 
            // miEditUndelete
            // 
            this.miEditUndelete.Enabled = false;
            this.miEditUndelete.Name = "miEditUndelete";
            this.miEditUndelete.Size = new System.Drawing.Size(208, 22);
            this.miEditUndelete.Text = "&Undelete";
            this.miEditUndelete.Click += new System.EventHandler(this.miEditUndelete_Click);
            // 
            // miEditSelectAll
            // 
            this.miEditSelectAll.Name = "miEditSelectAll";
            this.miEditSelectAll.ShortcutKeyDisplayString = "Ctrl+A";
            this.miEditSelectAll.Size = new System.Drawing.Size(208, 22);
            this.miEditSelectAll.Text = "Select &All";
            this.miEditSelectAll.Click += new System.EventHandler(this.miEditSelectAll_Click);
            // 
            // miEditUnlock
            // 
            this.miEditUnlock.Name = "miEditUnlock";
            this.miEditUnlock.ShortcutKeys = System.Windows.Forms.Keys.F2;
            this.miEditUnlock.Size = new System.Drawing.Size(208, 22);
            this.miEditUnlock.Text = "Unlock for &Editing";
            this.miEditUnlock.Click += new System.EventHandler(this.miEditUnlock_Click);
            // 
            // miEditMark
            // 
            this.miEditMark.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miEditMarkStrikeout,
            this.miEditMarkRed,
            this.miEditMarkBlue,
            this.miEditMarkGreen,
            this.miEditMarkGold,
            miEditMarkSplit1,
            this.miEditMarkUnmark});
            this.miEditMark.Name = "miEditMark";
            this.miEditMark.Size = new System.Drawing.Size(208, 22);
            this.miEditMark.Text = "&Mark";
            // 
            // miEditMarkStrikeout
            // 
            this.miEditMarkStrikeout.Name = "miEditMarkStrikeout";
            this.miEditMarkStrikeout.Size = new System.Drawing.Size(127, 22);
            this.miEditMarkStrikeout.Text = "&Strikeout";
            this.miEditMarkStrikeout.Click += new System.EventHandler(this.miEditMarkStrikeout_Click);
            // 
            // miEditMarkRed
            // 
            this.miEditMarkRed.Name = "miEditMarkRed";
            this.miEditMarkRed.Size = new System.Drawing.Size(127, 22);
            this.miEditMarkRed.Text = "&Red";
            this.miEditMarkRed.Click += new System.EventHandler(this.miEditMarkRed_Click);
            // 
            // miEditMarkBlue
            // 
            this.miEditMarkBlue.Name = "miEditMarkBlue";
            this.miEditMarkBlue.Size = new System.Drawing.Size(127, 22);
            this.miEditMarkBlue.Text = "&Blue";
            this.miEditMarkBlue.Click += new System.EventHandler(this.miEditMarkBlue_Click);
            // 
            // miEditMarkGreen
            // 
            this.miEditMarkGreen.Name = "miEditMarkGreen";
            this.miEditMarkGreen.Size = new System.Drawing.Size(127, 22);
            this.miEditMarkGreen.Text = "&Green";
            this.miEditMarkGreen.Click += new System.EventHandler(this.miEditMarkGreen_Click);
            // 
            // miEditMarkGold
            // 
            this.miEditMarkGold.Name = "miEditMarkGold";
            this.miEditMarkGold.Size = new System.Drawing.Size(127, 22);
            this.miEditMarkGold.Text = "Gol&d";
            this.miEditMarkGold.Click += new System.EventHandler(this.miEditMarkGold_Click);
            // 
            // miEditMarkUnmark
            // 
            this.miEditMarkUnmark.Name = "miEditMarkUnmark";
            this.miEditMarkUnmark.Size = new System.Drawing.Size(127, 22);
            this.miEditMarkUnmark.Text = "&Unmark";
            this.miEditMarkUnmark.Click += new System.EventHandler(this.miEditMarkUnmark_Click);
            // 
            // miEditFind
            // 
            this.miEditFind.Name = "miEditFind";
            this.miEditFind.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.F)));
            this.miEditFind.Size = new System.Drawing.Size(208, 22);
            this.miEditFind.Text = "&Find Exchanges";
            this.miEditFind.Click += new System.EventHandler(this.miEditFind_Click);
            // 
            // miRules
            // 
            this.miRules.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miRulesCustomize,
            this.tsmiRulesSplit1,
            this.miRulesRequireAuth,
            this.miRulesAutoDecode,
            this.miRulesHideCONNECTs,
            this.miRulesHideImages,
            this.tsmiRulesSplit2,
            this.miRulesHosts});
            this.miRules.Name = "miRules";
            this.miRules.Size = new System.Drawing.Size(51, 21);
            this.miRules.Text = "&Rules";
            // 
            // miRulesCustomize
            // 
            this.miRulesCustomize.Name = "miRulesCustomize";
            this.miRulesCustomize.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.R)));
            this.miRulesCustomize.Size = new System.Drawing.Size(246, 22);
            this.miRulesCustomize.Text = "Customize &Rules...";
            this.miRulesCustomize.Click += new System.EventHandler(this.miRulesCustomize_Click);
            // 
            // tsmiRulesSplit1
            // 
            this.tsmiRulesSplit1.Name = "tsmiRulesSplit1";
            this.tsmiRulesSplit1.Size = new System.Drawing.Size(243, 6);
            // 
            // miRulesRequireAuth
            // 
            this.miRulesRequireAuth.CheckOnClick = true;
            this.miRulesRequireAuth.Name = "miRulesRequireAuth";
            this.miRulesRequireAuth.Size = new System.Drawing.Size(246, 22);
            this.miRulesRequireAuth.Text = "Require &Proxy Authentication";
            this.miRulesRequireAuth.CheckedChanged += new System.EventHandler(this.miRulesRequireAuth_CheckedChanged);
            // 
            // miRulesAutoDecode
            // 
            this.miRulesAutoDecode.CheckOnClick = true;
            this.miRulesAutoDecode.Name = "miRulesAutoDecode";
            this.miRulesAutoDecode.Size = new System.Drawing.Size(246, 22);
            this.miRulesAutoDecode.Text = "Auto-&Decompress Exchanges";
            this.miRulesAutoDecode.CheckedChanged += new System.EventHandler(this.miRulesAutoDecode_CheckedChanged);
            // 
            // miRulesHideCONNECTs
            // 
            this.miRulesHideCONNECTs.CheckOnClick = true;
            this.miRulesHideCONNECTs.Name = "miRulesHideCONNECTs";
            this.miRulesHideCONNECTs.Size = new System.Drawing.Size(246, 22);
            this.miRulesHideCONNECTs.Text = "Hide &CONNECT Tunnels";
            this.miRulesHideCONNECTs.CheckedChanged += new System.EventHandler(this.miRulesHideCONNECTs_CheckedChanged);
            // 
            // miRulesHideImages
            // 
            this.miRulesHideImages.CheckOnClick = true;
            this.miRulesHideImages.Name = "miRulesHideImages";
            this.miRulesHideImages.Size = new System.Drawing.Size(246, 22);
            this.miRulesHideImages.Text = "Hide &Images";
            this.miRulesHideImages.CheckedChanged += new System.EventHandler(this.miRulesHideImages_CheckedChanged);
            // 
            // tsmiRulesSplit2
            // 
            this.tsmiRulesSplit2.Name = "tsmiRulesSplit2";
            this.tsmiRulesSplit2.Size = new System.Drawing.Size(243, 6);
            // 
            // miRulesHosts
            // 
            this.miRulesHosts.Name = "miRulesHosts";
            this.miRulesHosts.Size = new System.Drawing.Size(246, 22);
            this.miRulesHosts.Text = "&HOSTS...";
            this.miRulesHosts.Click += new System.EventHandler(this.miRulesHosts_Click);
            // 
            // miTools
            // 
            this.miTools.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miToolsOptions,
            miToolsSplitter1,
            this.miTextWizard});
            this.miTools.Name = "miTools";
            this.miTools.Size = new System.Drawing.Size(51, 21);
            this.miTools.Text = "&Tools";
            // 
            // miToolsOptions
            // 
            this.miToolsOptions.Name = "miToolsOptions";
            this.miToolsOptions.Size = new System.Drawing.Size(205, 22);
            this.miToolsOptions.Text = "Clearinet &Options...";
            this.miToolsOptions.ToolTipText = "Change Clearinet\'s Configuration Options";
            this.miToolsOptions.Click += new System.EventHandler(this.miToolsOptions_Click);
            // 
            // miTextWizard
            // 
            this.miTextWizard.Name = "miTextWizard";
            this.miTextWizard.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.E)));
            this.miTextWizard.Size = new System.Drawing.Size(205, 22);
            this.miTextWizard.Text = "T&extransform...";
            this.miTextWizard.ToolTipText = "The Textransform encodes and decodes text.";
            this.miTextWizard.Click += new System.EventHandler(this.miTextWizard_Click);
            // 
            // miView
            // 
            this.miView.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miViewStayOnTop,
            this.miViewMinimize,
            miViewSplitter1,
            this.miViewStatistics,
            this.miViewInspectors,
            this.miViewComposer,
            this.miViewTabs,
            miViewSplitter2,
            this.miViewAutoScroll,
            this.miViewSquish,
            miViewSplitter3,
            this.miViewRefresh});
            this.miView.Name = "miView";
            this.miView.Size = new System.Drawing.Size(47, 21);
            this.miView.Text = "&View";
            // 
            // miViewStayOnTop
            // 
            this.miViewStayOnTop.CheckOnClick = true;
            this.miViewStayOnTop.Name = "miViewStayOnTop";
            this.miViewStayOnTop.Size = new System.Drawing.Size(224, 22);
            this.miViewStayOnTop.Text = "Stay on &Top";
            this.miViewStayOnTop.CheckedChanged += new System.EventHandler(this.miViewStayOnTop_CheckedChanged);
            // 
            // miViewMinimize
            // 
            this.miViewMinimize.Name = "miViewMinimize";
            this.miViewMinimize.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.M)));
            this.miViewMinimize.Size = new System.Drawing.Size(224, 22);
            this.miViewMinimize.Text = "&Minimize to Tray";
            this.miViewMinimize.Click += new System.EventHandler(this.miViewMinimize_Click);
            // 
            // miViewStatistics
            // 
            this.miViewStatistics.Name = "miViewStatistics";
            this.miViewStatistics.ShortcutKeys = System.Windows.Forms.Keys.F7;
            this.miViewStatistics.Size = new System.Drawing.Size(224, 22);
            this.miViewStatistics.Text = "&Statistics";
            this.miViewStatistics.Click += new System.EventHandler(this.miViewStatistics_Click);
            // 
            // miViewInspectors
            // 
            this.miViewInspectors.Name = "miViewInspectors";
            this.miViewInspectors.ShortcutKeys = System.Windows.Forms.Keys.F8;
            this.miViewInspectors.Size = new System.Drawing.Size(224, 22);
            this.miViewInspectors.Text = "&Inspectors";
            this.miViewInspectors.Click += new System.EventHandler(this.miViewInspectors_Click);
            // 
            // miViewComposer
            // 
            this.miViewComposer.Name = "miViewComposer";
            this.miViewComposer.ShortcutKeys = System.Windows.Forms.Keys.F9;
            this.miViewComposer.Size = new System.Drawing.Size(224, 22);
            this.miViewComposer.Text = "&Composer";
            this.miViewComposer.Click += new System.EventHandler(this.miViewComposer_Click);
            // 
            // miViewTabs
            // 
            this.miViewTabs.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miViewTabsAboutConfig});
            this.miViewTabs.Name = "miViewTabs";
            this.miViewTabs.Size = new System.Drawing.Size(224, 22);
            this.miViewTabs.Text = "Extra Ta&bs";
            // 
            // miViewTabsAboutConfig
            // 
            this.miViewTabsAboutConfig.Name = "miViewTabsAboutConfig";
            this.miViewTabsAboutConfig.Size = new System.Drawing.Size(149, 22);
            this.miViewTabsAboutConfig.Text = "&about:config";
            this.miViewTabsAboutConfig.Click += new System.EventHandler(this.miViewTabsAboutConfig_Click);
            // 
            // miViewAutoScroll
            // 
            this.miViewAutoScroll.Checked = true;
            this.miViewAutoScroll.CheckOnClick = true;
            this.miViewAutoScroll.CheckState = System.Windows.Forms.CheckState.Checked;
            this.miViewAutoScroll.Name = "miViewAutoScroll";
            this.miViewAutoScroll.Size = new System.Drawing.Size(224, 22);
            this.miViewAutoScroll.Text = "Sm&artScroll Exchange List";
            this.miViewAutoScroll.Click += new System.EventHandler(this.miViewAutoScroll_Click);
            // 
            // miViewSquish
            // 
            this.miViewSquish.Name = "miViewSquish";
            this.miViewSquish.ShortcutKeys = System.Windows.Forms.Keys.F6;
            this.miViewSquish.Size = new System.Drawing.Size(224, 22);
            this.miViewSquish.Text = "Squish Exchange &List";
            this.miViewSquish.Click += new System.EventHandler(this.miViewSquish_Click);
            // 
            // miViewRefresh
            // 
            this.miViewRefresh.Name = "miViewRefresh";
            this.miViewRefresh.ShortcutKeys = System.Windows.Forms.Keys.F5;
            this.miViewRefresh.Size = new System.Drawing.Size(224, 22);
            this.miViewRefresh.Text = "&Refresh";
            this.miViewRefresh.Click += new System.EventHandler(this.miViewRefresh_Click);
            // 
            // miHelp
            // 
            this.miHelp.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miHelpViewHelp,
            this.toolStripMenuItem1,
            this.miHelpDiscuss,
            this.miHelpBug,
            miHelpSplitter1,
            this.miHelpCheckForUpdates,
            this.miHelpAbout});
            this.miHelp.Name = "miHelp";
            this.miHelp.Size = new System.Drawing.Size(47, 21);
            this.miHelp.Text = "&Help";
            // 
            // miHelpViewHelp
            // 
            this.miHelpViewHelp.Name = "miHelpViewHelp";
            this.miHelpViewHelp.ShortcutKeys = System.Windows.Forms.Keys.F1;
            this.miHelpViewHelp.Size = new System.Drawing.Size(184, 22);
            this.miHelpViewHelp.Text = "View &Help...";
            this.miHelpViewHelp.Click += new System.EventHandler(this.miHelpViewHelp_Click);
            // 
            // toolStripMenuItem1
            // 
            this.toolStripMenuItem1.Name = "toolStripMenuItem1";
            this.toolStripMenuItem1.Size = new System.Drawing.Size(181, 6);
            // 
            // miHelpDiscuss
            // 
            this.miHelpDiscuss.Name = "miHelpDiscuss";
            this.miHelpDiscuss.Size = new System.Drawing.Size(184, 22);
            this.miHelpDiscuss.Text = "Dis&cuss...";
            this.miHelpDiscuss.Click += new System.EventHandler(this.miHelpDiscuss_Click);
            // 
            // miHelpBug
            // 
            this.miHelpBug.Name = "miHelpBug";
            this.miHelpBug.Size = new System.Drawing.Size(184, 22);
            this.miHelpBug.Text = "File a &bug...";
            this.miHelpBug.Click += new System.EventHandler(this.miHelpBug_Click);
            // 
            // miHelpCheckForUpdates
            // 
            this.miHelpCheckForUpdates.Name = "miHelpCheckForUpdates";
            this.miHelpCheckForUpdates.Size = new System.Drawing.Size(184, 22);
            this.miHelpCheckForUpdates.Text = "Check for &Updates";
            this.miHelpCheckForUpdates.Click += new System.EventHandler(this.miHelpCheckForUpdates_Click);
            // 
            // miHelpAbout
            // 
            this.miHelpAbout.Name = "miHelpAbout";
            this.miHelpAbout.Size = new System.Drawing.Size(184, 22);
            this.miHelpAbout.Text = "&About...";
            this.miHelpAbout.Click += new System.EventHandler(this.miHelpAbout_Click);
            // 
            // ssStatus
            // 
            this.ssStatus.ImageScalingSize = new System.Drawing.Size(20, 20);
            this.ssStatus.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.tssbCapture,
            this.tslSelCount,
            this.tslMemory,
            this.tslInfo});
            this.ssStatus.Location = new System.Drawing.Point(0, 596);
            this.ssStatus.Name = "ssStatus";
            this.ssStatus.Padding = new System.Windows.Forms.Padding(1, 0, 16, 0);
            this.ssStatus.Size = new System.Drawing.Size(1043, 31);
            this.ssStatus.TabIndex = 3;
            // 
            // tssbCapture
            // 
            this.tssbCapture.AutoSize = false;
            this.tssbCapture.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.tsmiCaptureAll,
            this.tsmiCaptureBrowsers,
            this.tsmiCaptureNonBrowser,
            this.tsmiCaptureNone});
            this.tssbCapture.Image = ((System.Drawing.Image)(resources.GetObject("tssbCapture.Image")));
            this.tssbCapture.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.tssbCapture.Name = "tssbCapture";
            this.tssbCapture.Size = new System.Drawing.Size(110, 29);
            this.tssbCapture.Text = "(Detached)";
            this.tssbCapture.ButtonClick += new System.EventHandler(this.tssbCapture_ButtonClick);
            // 
            // tsmiCaptureAll
            // 
            this.tsmiCaptureAll.Checked = true;
            this.tsmiCaptureAll.CheckState = System.Windows.Forms.CheckState.Checked;
            this.tsmiCaptureAll.Name = "tsmiCaptureAll";
            this.tsmiCaptureAll.Size = new System.Drawing.Size(184, 22);
            this.tsmiCaptureAll.Text = "Show All";
            // 
            // tsmiCaptureBrowsers
            // 
            this.tsmiCaptureBrowsers.Name = "tsmiCaptureBrowsers";
            this.tsmiCaptureBrowsers.Size = new System.Drawing.Size(184, 22);
            this.tsmiCaptureBrowsers.Text = "Browsers Only";
            // 
            // tsmiCaptureNonBrowser
            // 
            this.tsmiCaptureNonBrowser.Name = "tsmiCaptureNonBrowser";
            this.tsmiCaptureNonBrowser.Size = new System.Drawing.Size(184, 22);
            this.tsmiCaptureNonBrowser.Text = "Non-browser Only";
            // 
            // tsmiCaptureNone
            // 
            this.tsmiCaptureNone.Name = "tsmiCaptureNone";
            this.tsmiCaptureNone.Size = new System.Drawing.Size(184, 22);
            this.tsmiCaptureNone.Text = "Hide All";
            // 
            // tslSelCount
            // 
            this.tslSelCount.Name = "tslSelCount";
            this.tslSelCount.Padding = new System.Windows.Forms.Padding(10, 0, 10, 0);
            this.tslSelCount.Size = new System.Drawing.Size(35, 26);
            this.tslSelCount.Text = "0";
            this.tslSelCount.ToolTipText = "Number of Exchanges";
            // 
            // tslMemory
            // 
            this.tslMemory.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.tslMemory.Name = "tslMemory";
            this.tslMemory.Size = new System.Drawing.Size(23, 26);
            this.tslMemory.Text = "---";
            // 
            // tslInfo
            // 
            this.tslInfo.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.tslInfo.Name = "tslInfo";
            this.tslInfo.Size = new System.Drawing.Size(858, 26);
            this.tslInfo.Spring = true;
            this.tslInfo.Text = "Welcome to Clearinet!";
            this.tslInfo.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // tsToolbar
            // 
            this.tsToolbar.GripStyle = System.Windows.Forms.ToolStripGripStyle.Hidden;
            this.tsToolbar.ImageScalingSize = new System.Drawing.Size(20, 20);
            this.tsToolbar.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.tsmiNameViewer,
            this.tsbComment,
            this.tsbDecompress,
            this.tsbBrowse,
            this.tsddbRemove,
            this.tsddbKeepOnly,
            this.tsbScreenshot,
            this.tsbStopwatch,
            this.tssBeforeExt,
            this.tssAfterExt,
            this.tstxtLookup,
            this.tslVersion});
            this.tsToolbar.Location = new System.Drawing.Point(0, 27);
            this.tsToolbar.Name = "tsToolbar";
            this.tsToolbar.Size = new System.Drawing.Size(1043, 27);
            this.tsToolbar.TabIndex = 4;
            // 
            // tsmiNameViewer
            // 
            this.tsmiNameViewer.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.tsmiNameViewer.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold);
            this.tsmiNameViewer.Image = ((System.Drawing.Image)(resources.GetObject("tsmiNameViewer.Image")));
            this.tsmiNameViewer.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.tsmiNameViewer.Name = "tsmiNameViewer";
            this.tsmiNameViewer.Padding = new System.Windows.Forms.Padding(10, 0, 10, 0);
            this.tsmiNameViewer.Size = new System.Drawing.Size(74, 24);
            this.tsmiNameViewer.Text = "Viewer";
            this.tsmiNameViewer.Visible = false;
            this.tsmiNameViewer.Click += new System.EventHandler(this.tsmiNameViewer_Click);
            // 
            // tsbComment
            // 
            this.tsbComment.Image = global::Clearinet.Properties.Resources.PromptQuery;
            this.tsbComment.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.tsbComment.Name = "tsbComment";
            this.tsbComment.Size = new System.Drawing.Size(88, 24);
            this.tsbComment.Text = "Comment";
            this.tsbComment.ToolTipText = "Add a comment to the selected Exchanges.";
            this.tsbComment.Click += new System.EventHandler(this.tsbComment_Click);
            // 
            // tsbDecompress
            // 
            this.tsbDecompress.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.tsbDecompress.Image = ((System.Drawing.Image)(resources.GetObject("tsbDecompress.Image")));
            this.tsbDecompress.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.tsbDecompress.Name = "tsbDecompress";
            this.tsbDecompress.Size = new System.Drawing.Size(85, 24);
            this.tsbDecompress.Text = "Decompress";
            this.tsbDecompress.ToolTipText = "Decompress the selected Exchanges. Ctrl+Click to toggle for all future captured E" +
    "xchanges.";
            this.tsbDecompress.Click += new System.EventHandler(this.tsbDecompress_Click);
            // 
            // tsddbRemove
            // 
            this.tsddbRemove.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.tsddbRemove.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.tsmiRemoveAll,
            tssRemoveSplit1,
            this.tsmiRemoveConnects,
            tssRemoveSplit2,
            this.tsmiRemoveImages,
            this.tsmiRemoveDuplicateResponseBodies,
            this.tsmiNon200Response});
            this.tsddbRemove.Image = ((System.Drawing.Image)(resources.GetObject("tsddbRemove.Image")));
            this.tsddbRemove.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.tsddbRemove.Name = "tsddbRemove";
            this.tsddbRemove.Size = new System.Drawing.Size(68, 24);
            this.tsddbRemove.Text = "Remove";
            this.tsddbRemove.ToolTipText = "Remove";
            // 
            // tsmiRemoveAll
            // 
            this.tsmiRemoveAll.Name = "tsmiRemoveAll";
            this.tsmiRemoveAll.Size = new System.Drawing.Size(234, 22);
            this.tsmiRemoveAll.Text = "All Exchanges";
            this.tsmiRemoveAll.Click += new System.EventHandler(this.tsmiRemoveAll_Click);
            // 
            // tsmiRemoveConnects
            // 
            this.tsmiRemoveConnects.Name = "tsmiRemoveConnects";
            this.tsmiRemoveConnects.Size = new System.Drawing.Size(234, 22);
            this.tsmiRemoveConnects.Text = "&CONNECTs";
            this.tsmiRemoveConnects.Click += new System.EventHandler(this.tsmiRemoveConnects_Click);
            // 
            // tsmiRemoveImages
            // 
            this.tsmiRemoveImages.Name = "tsmiRemoveImages";
            this.tsmiRemoveImages.Size = new System.Drawing.Size(234, 22);
            this.tsmiRemoveImages.Text = "&Images";
            this.tsmiRemoveImages.Click += new System.EventHandler(this.tsmiRemoveImages_Click);
            // 
            // tsmiRemoveDuplicateResponseBodies
            // 
            this.tsmiRemoveDuplicateResponseBodies.Name = "tsmiRemoveDuplicateResponseBodies";
            this.tsmiRemoveDuplicateResponseBodies.Size = new System.Drawing.Size(234, 22);
            this.tsmiRemoveDuplicateResponseBodies.Text = "&Duplicate Response Bodies";
            this.tsmiRemoveDuplicateResponseBodies.Click += new System.EventHandler(this.tsmiRemoveDuplicateResponseBodies_Click);
            // 
            // tsmiNon200Response
            // 
            this.tsmiNon200Response.Name = "tsmiNon200Response";
            this.tsmiNon200Response.Size = new System.Drawing.Size(234, 22);
            this.tsmiNon200Response.Text = "Non-&200 Responses";
            this.tsmiNon200Response.Click += new System.EventHandler(this.tsmiNon200Response_Click);
            // 
            // tsddbKeepOnly
            // 
            this.tsddbKeepOnly.Name = "tsddbKeepOnly";
            this.tsddbKeepOnly.Size = new System.Drawing.Size(137, 24);
            this.tsddbKeepOnly.Text = "Keep: All Exchanges";
            // 
            // tsbScreenshot
            // 
            this.tsbScreenshot.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
            this.tsbScreenshot.Image = ((System.Drawing.Image)(resources.GetObject("tsbScreenshot.Image")));
            this.tsbScreenshot.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.tsbScreenshot.Name = "tsbScreenshot";
            this.tsbScreenshot.Size = new System.Drawing.Size(24, 24);
            this.tsbScreenshot.Text = "Screenshot";
            this.tsbScreenshot.ToolTipText = "Store a screenshot\n(Ctrl+Click for instant)";
            this.tsbScreenshot.Click += new System.EventHandler(this.tsbScreenshot_Click);
            // 
            // tsbStopwatch
            // 
            this.tsbStopwatch.AccessibleName = "Stopwatch";
            this.tsbStopwatch.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.tsbStopwatch.Name = "tsbStopwatch";
            this.tsbStopwatch.Size = new System.Drawing.Size(30, 24);
            this.tsbStopwatch.Text = "⏱️";
            this.tsbStopwatch.ToolTipText = "Basic timer. Left-click to start/stop, right-click to clear.";
            this.tsbStopwatch.Click += new System.EventHandler(this.tsbStopwatch_Click);
            this.tsbStopwatch.MouseDown += new System.Windows.Forms.MouseEventHandler(this.tsbStopwatch_MouseDown);
            // 
            // tssBeforeExt
            // 
            this.tssBeforeExt.Name = "tssBeforeExt";
            this.tssBeforeExt.Size = new System.Drawing.Size(6, 27);
            // 
            // tssAfterExt
            // 
            this.tssAfterExt.Name = "tssAfterExt";
            this.tssAfterExt.Size = new System.Drawing.Size(6, 27);
            // 
            // tstxtLookup
            // 
            this.tstxtLookup.Font = new System.Drawing.Font("Segoe UI", 9.75F);
            this.tstxtLookup.Name = "tstxtLookup";
            this.tstxtLookup.Size = new System.Drawing.Size(140, 27);
            this.tstxtLookup.KeyDown += new System.Windows.Forms.KeyEventHandler(this.tstxtLookup_KeyDown);
            this.tstxtLookup.KeyUp += new System.Windows.Forms.KeyEventHandler(this.tstxtLookup_KeyUp);
            // 
            // tslVersion
            // 
            this.tslVersion.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this.tslVersion.DoubleClickEnabled = true;
            this.tslVersion.ImageAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.tslVersion.Name = "tslVersion";
            this.tslVersion.Size = new System.Drawing.Size(58, 24);
            this.tslVersion.Text = "(version)";
            this.tslVersion.Click += new System.EventHandler(this.tslVersion_Click);
            // 
            // pnlTopGoldbar
            // 
            this.pnlTopGoldbar.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(222)))));
            this.pnlTopGoldbar.Controls.Add(this.lblTodo);
            this.pnlTopGoldbar.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlTopGoldbar.ForeColor = System.Drawing.Color.Black;
            this.pnlTopGoldbar.Location = new System.Drawing.Point(0, 54);
            this.pnlTopGoldbar.Margin = new System.Windows.Forms.Padding(4);
            this.pnlTopGoldbar.Name = "pnlTopGoldbar";
            this.pnlTopGoldbar.Size = new System.Drawing.Size(1043, 24);
            this.pnlTopGoldbar.TabIndex = 5;
            this.pnlTopGoldbar.Visible = false;
            // 
            // lblTodo
            // 
            this.lblTodo.AutoSize = true;
            this.lblTodo.Font = new System.Drawing.Font("Segoe UI", 10.2F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblTodo.Location = new System.Drawing.Point(393, 2);
            this.lblTodo.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.lblTodo.Name = "lblTodo";
            this.lblTodo.Size = new System.Drawing.Size(206, 19);
            this.lblTodo.TabIndex = 3;
            this.lblTodo.Text = "Soon, cool stuff will appear here.";
            // 
            // pnlLeft
            // 
            this.pnlLeft.Controls.Add(this.lvExchanges);
            this.pnlLeft.Controls.Add(this.pnlLeftBottom);
            this.pnlLeft.Controls.Add(this.txtQuickExec);
            this.pnlLeft.Dock = System.Windows.Forms.DockStyle.Left;
            this.pnlLeft.Location = new System.Drawing.Point(0, 78);
            this.pnlLeft.Margin = new System.Windows.Forms.Padding(4);
            this.pnlLeft.Name = "pnlLeft";
            this.pnlLeft.Size = new System.Drawing.Size(357, 518);
            this.pnlLeft.TabIndex = 6;
            // 
            // lvExchanges
            // 
            this.lvExchanges.Activation = System.Windows.Forms.ItemActivation.OneClick;
            this.lvExchanges.AllowColumnReorder = true;
            this.lvExchanges.AllowDrop = true;
            this.lvExchanges.AutoArrange = false;
            this.lvExchanges.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.lvExchanges.CausesValidation = false;
            this.lvExchanges.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] {
            this.colID,
            this.colResult,
            this.colMethod,
            this.colScheme,
            this.colHost,
            this.colPath,
            this.colResponseSize,
            this.colMediaType,
            this.colProcess,
            this.colComments});
            this.lvExchanges.ContextMenuStrip = this.mnuExchange;
            this.lvExchanges.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lvExchanges.EmptyText = "No Exchanges captured or loaded (or all are hidden)";
            this.lvExchanges.FullRowSelect = true;
            this.lvExchanges.HideSelection = false;
            this.lvExchanges.LabelWrap = false;
            this.lvExchanges.Location = new System.Drawing.Point(0, 0);
            this.lvExchanges.Margin = new System.Windows.Forms.Padding(4);
            this.lvExchanges.Name = "lvExchanges";
            this.lvExchanges.Size = new System.Drawing.Size(357, 474);
            this.lvExchanges.Sorting = System.Windows.Forms.SortOrder.Ascending;
            this.lvExchanges.TabIndex = 3;
            this.lvExchanges.UseCompatibleStateImageBehavior = false;
            this.lvExchanges.View = System.Windows.Forms.View.Details;
            this.lvExchanges.SelectedIndexChanged += new System.EventHandler(this.lvExchanges_SelectedIndexChanged);
            this.lvExchanges.DragDrop += new System.Windows.Forms.DragEventHandler(this.lvExchanges_DragDrop);
            this.lvExchanges.DragEnter += new System.Windows.Forms.DragEventHandler(this.lvExchanges_DragEnter);
            this.lvExchanges.DoubleClick += new System.EventHandler(this.lvExchanges_DoubleClick);
            this.lvExchanges.KeyDown += new System.Windows.Forms.KeyEventHandler(this.lvExchanges_KeyDown);
            this.lvExchanges.KeyUp += new System.Windows.Forms.KeyEventHandler(this.lvExchanges_KeyUp);
            this.lvExchanges.MouseDown += new System.Windows.Forms.MouseEventHandler(this.lvExchanges_MouseDown);
            // 
            // colID
            // 
            this.colID.Text = "#";
            this.colID.Width = 30;
            // 
            // colResult
            // 
            this.colResult.Text = "Result";
            this.colResult.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            // 
            // colMethod
            // 
            this.colMethod.Text = "Method";
            this.colMethod.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            this.colMethod.Width = 80;
            // 
            // colScheme
            // 
            this.colScheme.Text = "Protocol";
            this.colScheme.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            // 
            // colHost
            // 
            this.colHost.Text = "Host";
            this.colHost.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.colHost.Width = 200;
            // 
            // colPath
            // 
            this.colPath.Text = "Path";
            this.colPath.Width = 500;
            // 
            // colResponseSize
            // 
            this.colResponseSize.Text = "Body";
            this.colResponseSize.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.colResponseSize.Width = 80;
            // 
            // colMediaType
            // 
            this.colMediaType.Text = "MediaType";
            this.colMediaType.Width = 100;
            // 
            // colProcess
            // 
            this.colProcess.Text = "Process";
            this.colProcess.Width = 80;
            // 
            // colComments
            // 
            this.colComments.Text = "Comments";
            this.colComments.Width = 200;
            // 
            // mnuExchange
            // 
            this.mnuExchange.ImageScalingSize = new System.Drawing.Size(20, 20);
            this.mnuExchange.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.mnuExchangeCopy,
            this.miExchangeReplay,
            this.miExchangeSelect,
            this.miExchangeDiffer,
            this.toolStripMenuItem3,
            this.miExchangeInsertSplitter,
            this.toolStripMenuItem5,
            this.miExchangeProperties});
            this.mnuExchange.Name = "mnuExchange";
            this.mnuExchange.ShowImageMargin = false;
            this.mnuExchange.Size = new System.Drawing.Size(183, 148);
            this.mnuExchange.Opening += new System.ComponentModel.CancelEventHandler(this.mnuExchange_Opening);
            // 
            // mnuExchangeCopy
            // 
            this.mnuExchangeCopy.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miExchangeCopyUrl,
            this.miExchangeCopyHeaders,
            this.toolStripMenuItem6,
            this.miExchangeCopyColumn});
            this.mnuExchangeCopy.Name = "mnuExchangeCopy";
            this.mnuExchangeCopy.Size = new System.Drawing.Size(182, 22);
            this.mnuExchangeCopy.Text = "&Copy";
            this.mnuExchangeCopy.DropDownOpening += new System.EventHandler(this.mnuExchangeCopy_DropDownOpening);
            // 
            // miExchangeCopyUrl
            // 
            this.miExchangeCopyUrl.Name = "miExchangeCopyUrl";
            this.miExchangeCopyUrl.ShortcutKeyDisplayString = "Ctrl+U";
            this.miExchangeCopyUrl.Size = new System.Drawing.Size(165, 22);
            this.miExchangeCopyUrl.Text = "Just &Url";
            this.miExchangeCopyUrl.Click += new System.EventHandler(this.miExchangeCopyUrl_Click);
            // 
            // miExchangeCopyHeaders
            // 
            this.miExchangeCopyHeaders.Name = "miExchangeCopyHeaders";
            this.miExchangeCopyHeaders.Size = new System.Drawing.Size(165, 22);
            this.miExchangeCopyHeaders.Text = "&Headers";
            this.miExchangeCopyHeaders.Click += new System.EventHandler(this.miExchangeCopyHeaders_Click);
            // 
            // toolStripMenuItem6
            // 
            this.toolStripMenuItem6.Name = "toolStripMenuItem6";
            this.toolStripMenuItem6.Size = new System.Drawing.Size(162, 6);
            // 
            // miExchangeCopyColumn
            // 
            this.miExchangeCopyColumn.Name = "miExchangeCopyColumn";
            this.miExchangeCopyColumn.Size = new System.Drawing.Size(165, 22);
            this.miExchangeCopyColumn.Text = "(This Column)";
            this.miExchangeCopyColumn.Click += new System.EventHandler(this.miExchangeCopyColumn_Click);
            // 
            // miExchangeReplay
            // 
            this.miExchangeReplay.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miReplayReplay,
            this.miReplayUnconditionally,
            this.miReplayWithBreakpoint,
            this.miReplayWithComposer,
            this.toolStripMenuItem4,
            this.miExchangeReplayBrowser});
            this.miExchangeReplay.Name = "miExchangeReplay";
            this.miExchangeReplay.Size = new System.Drawing.Size(182, 22);
            this.miExchangeReplay.Text = "&Replay";
            // 
            // miReplayReplay
            // 
            this.miReplayReplay.Name = "miReplayReplay";
            this.miReplayReplay.ShortcutKeyDisplayString = "R";
            this.miReplayReplay.Size = new System.Drawing.Size(225, 22);
            this.miReplayReplay.Text = "&Replay now";
            this.miReplayReplay.Click += new System.EventHandler(this.miReplayReplay_Click);
            // 
            // miReplayUnconditionally
            // 
            this.miReplayUnconditionally.Name = "miReplayUnconditionally";
            this.miReplayUnconditionally.ShortcutKeyDisplayString = "U";
            this.miReplayUnconditionally.Size = new System.Drawing.Size(225, 22);
            this.miReplayUnconditionally.Text = "Replay &Unconditionally";
            this.miReplayUnconditionally.Click += new System.EventHandler(this.miReplayUnconditionally_Click);
            // 
            // miReplayWithBreakpoint
            // 
            this.miReplayWithBreakpoint.Name = "miReplayWithBreakpoint";
            this.miReplayWithBreakpoint.Size = new System.Drawing.Size(225, 22);
            this.miReplayWithBreakpoint.Text = "Replay with Brea&kpoint";
            this.miReplayWithBreakpoint.Click += new System.EventHandler(this.miReplayWithBreakpoint_Click);
            // 
            // miReplayWithComposer
            // 
            this.miReplayWithComposer.Name = "miReplayWithComposer";
            this.miReplayWithComposer.Size = new System.Drawing.Size(225, 22);
            this.miReplayWithComposer.Text = "Replay with &Composer";
            this.miReplayWithComposer.Click += new System.EventHandler(this.miReplayWithComposer_Click);
            // 
            // toolStripMenuItem4
            // 
            this.toolStripMenuItem4.Name = "toolStripMenuItem4";
            this.toolStripMenuItem4.Size = new System.Drawing.Size(222, 6);
            // 
            // miExchangeReplayBrowser
            // 
            this.miExchangeReplayBrowser.Name = "miExchangeReplayBrowser";
            this.miExchangeReplayBrowser.Size = new System.Drawing.Size(225, 22);
            this.miExchangeReplayBrowser.Text = "Replay with &Browser";
            this.miExchangeReplayBrowser.Click += new System.EventHandler(this.miExchangeReplayBrowser_Click);
            // 
            // miExchangeSelect
            // 
            this.miExchangeSelect.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miExchangeSelectDuplicates,
            this.miExchangeSelectMatchingColumn});
            this.miExchangeSelect.Name = "miExchangeSelect";
            this.miExchangeSelect.Size = new System.Drawing.Size(182, 22);
            this.miExchangeSelect.Text = "Se&lect";
            this.miExchangeSelect.DropDownOpening += new System.EventHandler(this.miExchangeSelect_DropDownOpening);
            // 
            // miExchangeSelectDuplicates
            // 
            this.miExchangeSelectDuplicates.Name = "miExchangeSelectDuplicates";
            this.miExchangeSelectDuplicates.ShortcutKeyDisplayString = "D";
            this.miExchangeSelectDuplicates.Size = new System.Drawing.Size(213, 22);
            this.miExchangeSelectDuplicates.Text = "&Duplicate Requests";
            this.miExchangeSelectDuplicates.Click += new System.EventHandler(this.miExchangeSelectDuplicates_Click);
            // 
            // miExchangeSelectMatchingColumn
            // 
            this.miExchangeSelectMatchingColumn.Name = "miExchangeSelectMatchingColumn";
            this.miExchangeSelectMatchingColumn.Size = new System.Drawing.Size(213, 22);
            this.miExchangeSelectMatchingColumn.Text = "&Matching Column Value";
            this.miExchangeSelectMatchingColumn.Click += new System.EventHandler(this.miExchangeSelectMatchingColumn_Click);
            // 
            // miExchangeDiffer
            // 
            this.miExchangeDiffer.Name = "miExchangeDiffer";
            this.miExchangeDiffer.ShortcutKeyDisplayString = "Ctrl+W";
            this.miExchangeDiffer.Size = new System.Drawing.Size(182, 22);
            this.miExchangeDiffer.Text = "&Diff...";
            this.miExchangeDiffer.Click += new System.EventHandler(this.miExchangeDiffer_Click);
            // 
            // toolStripMenuItem3
            // 
            this.toolStripMenuItem3.Name = "toolStripMenuItem3";
            this.toolStripMenuItem3.Size = new System.Drawing.Size(179, 6);
            // 
            // miExchangeInsertSplitter
            // 
            this.miExchangeInsertSplitter.Name = "miExchangeInsertSplitter";
            this.miExchangeInsertSplitter.ShortcutKeyDisplayString = "=";
            this.miExchangeInsertSplitter.Size = new System.Drawing.Size(182, 22);
            this.miExchangeInsertSplitter.Text = "Insert Divider";
            this.miExchangeInsertSplitter.Click += new System.EventHandler(this.miExchangeInsertSplitter_Click);
            // 
            // toolStripMenuItem5
            // 
            this.toolStripMenuItem5.Name = "toolStripMenuItem5";
            this.toolStripMenuItem5.Size = new System.Drawing.Size(179, 6);
            // 
            // miExchangeProperties
            // 
            this.miExchangeProperties.Name = "miExchangeProperties";
            this.miExchangeProperties.ShortcutKeyDisplayString = "Alt+Enter";
            this.miExchangeProperties.Size = new System.Drawing.Size(182, 22);
            this.miExchangeProperties.Text = "&Properties...";
            this.miExchangeProperties.Click += new System.EventHandler(this.miExchangeProperties_Click);
            // 
            // pnlLeftBottom
            // 
            this.pnlLeftBottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.pnlLeftBottom.Location = new System.Drawing.Point(0, 474);
            this.pnlLeftBottom.Name = "pnlLeftBottom";
            this.pnlLeftBottom.Size = new System.Drawing.Size(357, 22);
            this.pnlLeftBottom.TabIndex = 5;
            this.pnlLeftBottom.Visible = false;
            // 
            // txtQuickExec
            // 
            this.txtQuickExec.AllowDrop = true;
            this.txtQuickExec.BackColor = System.Drawing.Color.Black;
            this.txtQuickExec.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.txtQuickExec.CueText = "[Ctrl+P] Type a command or HELP";
            this.txtQuickExec.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.txtQuickExec.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.txtQuickExec.ForeColor = System.Drawing.Color.Cyan;
            this.txtQuickExec.Location = new System.Drawing.Point(0, 496);
            this.txtQuickExec.Margin = new System.Windows.Forms.Padding(4);
            this.txtQuickExec.Name = "txtQuickExec";
            this.txtQuickExec.Size = new System.Drawing.Size(357, 22);
            this.txtQuickExec.TabIndex = 4;
            this.txtQuickExec.OnExecute += new Clearinet.ExecuteHandler(this.txtQuickExec_OnExecute);
            // 
            // pnlMain
            // 
            this.pnlMain.Controls.Add(this.tabsViews);
            this.pnlMain.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlMain.Location = new System.Drawing.Point(357, 78);
            this.pnlMain.Margin = new System.Windows.Forms.Padding(4);
            this.pnlMain.Name = "pnlMain";
            this.pnlMain.Size = new System.Drawing.Size(686, 518);
            this.pnlMain.TabIndex = 7;
            // 
            // tabsViews
            // 
            this.tabsViews.AllowDrop = true;
            this.tabsViews.Controls.Add(this.pageStatistics);
            this.tabsViews.Controls.Add(this.pageInspectors);
            this.tabsViews.Controls.Add(this.pageEncore);
            this.tabsViews.Controls.Add(this.pageComposer);
            this.tabsViews.Controls.Add(this.pageLog);
            this.tabsViews.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tabsViews.ImageList = this.imglistIcons;
            this.tabsViews.Location = new System.Drawing.Point(0, 0);
            this.tabsViews.Margin = new System.Windows.Forms.Padding(4);
            this.tabsViews.Multiline = true;
            this.tabsViews.Name = "tabsViews";
            this.tabsViews.SelectedIndex = 0;
            this.tabsViews.Size = new System.Drawing.Size(686, 518);
            this.tabsViews.TabIndex = 0;
            this.tabsViews.SelectedIndexChanged += new System.EventHandler(this.tabsViews_SelectedIndexChanged);
            this.tabsViews.DragOver += new System.Windows.Forms.DragEventHandler(this.tabsViews_DragOver);
            // 
            // pageStatistics
            // 
            this.pageStatistics.Controls.Add(this.rtbStatistics);
            this.pageStatistics.ImageIndex = 0;
            this.pageStatistics.Location = new System.Drawing.Point(4, 26);
            this.pageStatistics.Margin = new System.Windows.Forms.Padding(4);
            this.pageStatistics.Name = "pageStatistics";
            this.pageStatistics.Padding = new System.Windows.Forms.Padding(4);
            this.pageStatistics.Size = new System.Drawing.Size(678, 488);
            this.pageStatistics.TabIndex = 0;
            this.pageStatistics.Text = "Statistics";
            this.pageStatistics.UseVisualStyleBackColor = true;
            // 
            // rtbStatistics
            // 
            this.rtbStatistics.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.rtbStatistics.Dock = System.Windows.Forms.DockStyle.Fill;
            this.rtbStatistics.Font = new System.Drawing.Font("Consolas", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.rtbStatistics.Location = new System.Drawing.Point(4, 4);
            this.rtbStatistics.Name = "rtbStatistics";
            this.rtbStatistics.ReadOnly = true;
            this.rtbStatistics.Size = new System.Drawing.Size(670, 480);
            this.rtbStatistics.TabIndex = 0;
            this.rtbStatistics.Text = "";
            // 
            // pageInspectors
            // 
            this.pageInspectors.Controls.Add(this.tabsResponse);
            this.pageInspectors.Controls.Add(this.pnlTamper);
            this.pageInspectors.Controls.Add(this.splitRequestResponse);
            this.pageInspectors.Controls.Add(this.tabsRequest);
            this.pageInspectors.Location = new System.Drawing.Point(4, 26);
            this.pageInspectors.Margin = new System.Windows.Forms.Padding(4);
            this.pageInspectors.Name = "pageInspectors";
            this.pageInspectors.Padding = new System.Windows.Forms.Padding(4);
            this.pageInspectors.Size = new System.Drawing.Size(678, 488);
            this.pageInspectors.TabIndex = 1;
            this.pageInspectors.Text = "Inspectors";
            this.pageInspectors.UseVisualStyleBackColor = true;
            // 
            // tabsResponse
            // 
            this.tabsResponse.Appearance = System.Windows.Forms.TabAppearance.FlatButtons;
            this.tabsResponse.ContextMenuStrip = this.mnuInspectors;
            this.tabsResponse.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tabsResponse.Location = new System.Drawing.Point(4, 231);
            this.tabsResponse.Multiline = true;
            this.tabsResponse.Name = "tabsResponse";
            this.tabsResponse.SelectedIndex = 0;
            this.tabsResponse.Size = new System.Drawing.Size(670, 253);
            this.tabsResponse.TabIndex = 1;
            this.tabsResponse.SelectedIndexChanged += new System.EventHandler(this.tabsResponse_SelectedIndexChanged);
            // 
            // mnuInspectors
            // 
            this.mnuInspectors.ImageScalingSize = new System.Drawing.Size(20, 20);
            this.mnuInspectors.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miInspectorScreenshot,
            miInspectorSplitter,
            this.miInspectorAbout});
            this.mnuInspectors.Name = "mnuInspectors";
            this.mnuInspectors.Size = new System.Drawing.Size(141, 54);
            // 
            // miInspectorScreenshot
            // 
            this.miInspectorScreenshot.Name = "miInspectorScreenshot";
            this.miInspectorScreenshot.Size = new System.Drawing.Size(140, 22);
            this.miInspectorScreenshot.Text = "&Screenshot";
            this.miInspectorScreenshot.Click += new System.EventHandler(this.miInspectorScreenshot_Click);
            // 
            // miInspectorAbout
            // 
            this.miInspectorAbout.Name = "miInspectorAbout";
            this.miInspectorAbout.Size = new System.Drawing.Size(140, 22);
            this.miInspectorAbout.Text = "&About";
            this.miInspectorAbout.Click += new System.EventHandler(this.miInspectorAbout_Click);
            // 
            // pnlTamper
            // 
            this.pnlTamper.BackColor = System.Drawing.Color.Red;
            this.pnlTamper.Controls.Add(this.btnBreakAtResponse);
            this.pnlTamper.Controls.Add(this.lblBreakpointed);
            this.pnlTamper.Controls.Add(this.btnRunToComplete);
            this.pnlTamper.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlTamper.Location = new System.Drawing.Point(4, 201);
            this.pnlTamper.Name = "pnlTamper";
            this.pnlTamper.Size = new System.Drawing.Size(670, 30);
            this.pnlTamper.TabIndex = 2;
            this.pnlTamper.Visible = false;
            // 
            // btnBreakAtResponse
            // 
            this.btnBreakAtResponse.BackColor = System.Drawing.Color.Yellow;
            this.btnBreakAtResponse.Location = new System.Drawing.Point(200, 3);
            this.btnBreakAtResponse.Name = "btnBreakAtResponse";
            this.btnBreakAtResponse.Size = new System.Drawing.Size(200, 23);
            this.btnBreakAtResponse.TabIndex = 0;
            this.btnBreakAtResponse.Text = "&Break at Response";
            this.btnBreakAtResponse.UseVisualStyleBackColor = false;
            this.btnBreakAtResponse.Click += new System.EventHandler(this.btnBreakAtResponse_Click);
            // 
            // lblBreakpointed
            // 
            this.lblBreakpointed.Location = new System.Drawing.Point(3, 6);
            this.lblBreakpointed.Name = "lblBreakpointed";
            this.lblBreakpointed.Size = new System.Drawing.Size(191, 16);
            this.lblBreakpointed.TabIndex = 2;
            this.lblBreakpointed.Text = "Breakpoint hit; edit and...";
            this.lblBreakpointed.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // btnRunToComplete
            // 
            this.btnRunToComplete.BackColor = System.Drawing.Color.Chartreuse;
            this.btnRunToComplete.Location = new System.Drawing.Point(442, 3);
            this.btnRunToComplete.Name = "btnRunToComplete";
            this.btnRunToComplete.Size = new System.Drawing.Size(200, 23);
            this.btnRunToComplete.TabIndex = 1;
            this.btnRunToComplete.Text = "Resume";
            this.btnRunToComplete.UseVisualStyleBackColor = false;
            this.btnRunToComplete.Click += new System.EventHandler(this.btnRunToComplete_Click);
            // 
            // splitRequestResponse
            // 
            this.splitRequestResponse.BackColor = System.Drawing.Color.LightSlateGray;
            this.splitRequestResponse.Dock = System.Windows.Forms.DockStyle.Top;
            this.splitRequestResponse.Location = new System.Drawing.Point(4, 198);
            this.splitRequestResponse.Name = "splitRequestResponse";
            this.splitRequestResponse.Size = new System.Drawing.Size(670, 3);
            this.splitRequestResponse.TabIndex = 4;
            this.splitRequestResponse.TabStop = false;
            this.splitRequestResponse.DoubleClick += new System.EventHandler(this.SplitRequestResponse_DoubleClick);
            // 
            // tabsRequest
            // 
            this.tabsRequest.Appearance = System.Windows.Forms.TabAppearance.FlatButtons;
            this.tabsRequest.ContextMenuStrip = this.mnuInspectors;
            this.tabsRequest.Dock = System.Windows.Forms.DockStyle.Top;
            this.tabsRequest.Location = new System.Drawing.Point(4, 4);
            this.tabsRequest.Multiline = true;
            this.tabsRequest.Name = "tabsRequest";
            this.tabsRequest.SelectedIndex = 0;
            this.tabsRequest.Size = new System.Drawing.Size(670, 194);
            this.tabsRequest.TabIndex = 0;
            this.tabsRequest.SelectedIndexChanged += new System.EventHandler(this.tabsRequest_SelectedIndexChanged);
            // 
            // pageEncore
            // 
            this.pageEncore.Location = new System.Drawing.Point(4, 26);
            this.pageEncore.Margin = new System.Windows.Forms.Padding(4);
            this.pageEncore.Name = "pageEncore";
            this.pageEncore.Size = new System.Drawing.Size(678, 488);
            this.pageEncore.TabIndex = 2;
            this.pageEncore.Text = "Encore";
            this.pageEncore.UseVisualStyleBackColor = true;
            // 
            // pageComposer
            // 
            this.pageComposer.Location = new System.Drawing.Point(4, 26);
            this.pageComposer.Margin = new System.Windows.Forms.Padding(4);
            this.pageComposer.Name = "pageComposer";
            this.pageComposer.Size = new System.Drawing.Size(678, 488);
            this.pageComposer.TabIndex = 3;
            this.pageComposer.Text = "Composer";
            this.pageComposer.UseVisualStyleBackColor = true;
            // 
            // pageLog
            // 
            this.pageLog.Controls.Add(this.rtbLog);
            this.pageLog.Controls.Add(this.txtLogSearch);
            this.pageLog.Location = new System.Drawing.Point(4, 26);
            this.pageLog.Margin = new System.Windows.Forms.Padding(4);
            this.pageLog.Name = "pageLog";
            this.pageLog.Size = new System.Drawing.Size(678, 488);
            this.pageLog.TabIndex = 4;
            this.pageLog.Text = "Log";
            this.pageLog.UseVisualStyleBackColor = true;
            // 
            // rtbLog
            // 
            this.rtbLog.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.rtbLog.Dock = System.Windows.Forms.DockStyle.Fill;
            this.rtbLog.HideSelection = false;
            this.rtbLog.Location = new System.Drawing.Point(0, 0);
            this.rtbLog.Margin = new System.Windows.Forms.Padding(4);
            this.rtbLog.Name = "rtbLog";
            this.rtbLog.ReadOnly = true;
            this.rtbLog.Size = new System.Drawing.Size(678, 463);
            this.rtbLog.TabIndex = 0;
            this.rtbLog.Text = "";
            this.rtbLog.WordWrap = false;
            this.rtbLog.LinkClicked += new System.Windows.Forms.LinkClickedEventHandler(this.rtbLog_LinkClicked);
            this.rtbLog.KeyDown += new System.Windows.Forms.KeyEventHandler(this.rtbLog_KeyDown);
            // 
            // txtLogSearch
            // 
            this.txtLogSearch.AccessibleName = "Search log";
            this.txtLogSearch.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.txtLogSearch.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.txtLogSearch.Location = new System.Drawing.Point(0, 463);
            this.txtLogSearch.Name = "txtLogSearch";
            this.txtLogSearch.Size = new System.Drawing.Size(678, 25);
            this.txtLogSearch.TabIndex = 1;
            this.txtLogSearch.KeyDown += new System.Windows.Forms.KeyEventHandler(this.txtLogSearch_KeyDown);
            // 
            // imglistIcons
            // 
            this.imglistIcons.ImageStream = ((System.Windows.Forms.ImageListStreamer)(resources.GetObject("imglistIcons.ImageStream")));
            this.imglistIcons.TransparentColor = System.Drawing.Color.Magenta;
            this.imglistIcons.Images.SetKeyName(0, "imglistIconsC.bmp");
            // 
            // splitterMain
            // 
            this.splitterMain.BackColor = System.Drawing.Color.LightSlateGray;
            this.splitterMain.Location = new System.Drawing.Point(357, 78);
            this.splitterMain.Margin = new System.Windows.Forms.Padding(4);
            this.splitterMain.Name = "splitterMain";
            this.splitterMain.Size = new System.Drawing.Size(4, 518);
            this.splitterMain.TabIndex = 8;
            this.splitterMain.TabStop = false;
            this.splitterMain.DoubleClick += new System.EventHandler(this.splitterMain_DoubleClick);
            // 
            // tsbBrowse
            // 
            this.tsbBrowse.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.tsbBrowse.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.tsbBrowseChrome,
            this.tsbBrowseFirefox,
            this.tsbBrowseEdge});
            this.tsbBrowse.Image = ((System.Drawing.Image)(resources.GetObject("tsbBrowse.Image")));
            this.tsbBrowse.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.tsbBrowse.Name = "tsbBrowse";
            this.tsbBrowse.Size = new System.Drawing.Size(66, 24);
            this.tsbBrowse.Text = "Browse";
            this.tsbBrowse.TextImageRelation = System.Windows.Forms.TextImageRelation.TextBeforeImage;
            this.tsbBrowse.ButtonClick += new System.EventHandler(this.tsbBrowse_ButtonClick);
            // 
            // tsbBrowseChrome
            // 
            this.tsbBrowseChrome.Name = "tsbBrowseChrome";
            this.tsbBrowseChrome.Size = new System.Drawing.Size(180, 22);
            this.tsbBrowseChrome.Text = "&Chrome";
            this.tsbBrowseChrome.Click += new System.EventHandler(this.tsbBrowseChrome_Click);
            // 
            // tsbBrowseFirefox
            // 
            this.tsbBrowseFirefox.Name = "tsbBrowseFirefox";
            this.tsbBrowseFirefox.Size = new System.Drawing.Size(180, 22);
            this.tsbBrowseFirefox.Text = "&Firefox";
            this.tsbBrowseFirefox.Click += new System.EventHandler(this.tsbBrowseFirefox_Click);
            // 
            // tsbBrowseEdge
            // 
            this.tsbBrowseEdge.Name = "tsbBrowseEdge";
            this.tsbBrowseEdge.Size = new System.Drawing.Size(180, 22);
            this.tsbBrowseEdge.Text = "&Edge";
            this.tsbBrowseEdge.Click += new System.EventHandler(this.tsbBrowseEdge_Click);
            // 
            // frmViewer
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1043, 627);
            this.Controls.Add(this.splitterMain);
            this.Controls.Add(this.pnlMain);
            this.Controls.Add(this.pnlLeft);
            this.Controls.Add(this.pnlTopGoldbar);
            this.Controls.Add(this.tsToolbar);
            this.Controls.Add(this.ssStatus);
            this.Controls.Add(this.mnuMain);
            this.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.KeyPreview = true;
            this.MainMenuStrip = this.mnuMain;
            this.Margin = new System.Windows.Forms.Padding(5);
            this.MinimumSize = new System.Drawing.Size(464, 387);
            this.Name = "frmViewer";
            this.Text = "Clearinet Web Debugger";
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.frmViewer_FormClosing);
            this.Load += new System.EventHandler(this.frmViewer_Load);
            this.KeyDown += new System.Windows.Forms.KeyEventHandler(this.frmViewer_KeyDown);
            this.mnuMain.ResumeLayout(false);
            this.mnuMain.PerformLayout();
            this.ssStatus.ResumeLayout(false);
            this.ssStatus.PerformLayout();
            this.tsToolbar.ResumeLayout(false);
            this.tsToolbar.PerformLayout();
            this.pnlTopGoldbar.ResumeLayout(false);
            this.pnlTopGoldbar.PerformLayout();
            this.pnlLeft.ResumeLayout(false);
            this.pnlLeft.PerformLayout();
            this.mnuExchange.ResumeLayout(false);
            this.pnlMain.ResumeLayout(false);
            this.tabsViews.ResumeLayout(false);
            this.pageStatistics.ResumeLayout(false);
            this.pageInspectors.ResumeLayout(false);
            this.mnuInspectors.ResumeLayout(false);
            this.pnlTamper.ResumeLayout(false);
            this.pageLog.ResumeLayout(false);
            this.pageLog.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        // ISSUE: For reasons unknown, the Designer keeps detaching this.
        private void miEditUnlock_Click(object sender, EventArgs e)
        {
            Exchange xc = GetFirstSelectedExchange();
            // Toggle the state.
            var bWasUnlocked = xc.oFlags.ContainsKey("x-Unlocked");

            if (bWasUnlocked) {
                commitAnyRequestChanges(null, null);
                commitAnyResponseChanges(null, null);

                // Remove the flag AFTER telling the Inspector to commit its changes.
                xc.oFlags.TryRemove("x-Unlocked", out _);
                updateLVI(xc);
            }
            else {
                xc["x-Unlocked"] = "menu";
            }
            actUpdateInspector(true, true);
        }

        #endregion

        private System.Windows.Forms.MenuStrip mnuMain;
        private System.Windows.Forms.ToolStripMenuItem miFile;
        private System.Windows.Forms.ToolStripMenuItem miEdit;
        private System.Windows.Forms.ToolStripMenuItem miEditCopy;
        private System.Windows.Forms.ToolStripMenuItem miEditRemove;
        private System.Windows.Forms.ToolStripMenuItem miEditSelectAll;
        private System.Windows.Forms.ToolStripMenuItem miEditPasteAsExchanges;
        private System.Windows.Forms.ToolStripMenuItem miEditUndelete;
        private System.Windows.Forms.ToolStripMenuItem miEditMark;
        private System.Windows.Forms.ToolStripMenuItem miEditFind;
        private System.Windows.Forms.ToolStripMenuItem miRules;
        private System.Windows.Forms.ToolStripMenuItem miTools;
        private System.Windows.Forms.ToolStripMenuItem miToolsOptions;
        private System.Windows.Forms.ToolStripMenuItem miTextWizard;
        private System.Windows.Forms.ToolStripMenuItem miView;
        private System.Windows.Forms.ToolStripMenuItem miHelp;
        private System.Windows.Forms.ToolStripMenuItem miHelpDiscuss;
        private System.Windows.Forms.ToolStripMenuItem miHelpBug;
        private System.Windows.Forms.ToolStripMenuItem miHelpAbout;
        private System.Windows.Forms.ToolStripMenuItem miFileAttach;
        private System.Windows.Forms.ToolStripMenuItem miFileNewViewer;
        private System.Windows.Forms.ToolStripMenuItem miFileLoadSAZ;
        private System.Windows.Forms.ToolStripMenuItem mnuFileMRU;
        private System.Windows.Forms.ToolStripMenuItem miFileSave;
        private System.Windows.Forms.ToolStripMenuItem miFileSaveSAZ;
        private System.Windows.Forms.ToolStripMenuItem miEditUnlock;
        private System.Windows.Forms.ToolStripMenuItem miEditMarkStrikeout;
        private System.Windows.Forms.ToolStripMenuItem miEditMarkRed;
        private System.Windows.Forms.ToolStripMenuItem miEditMarkBlue;
        private System.Windows.Forms.ToolStripMenuItem miEditMarkGold;
        private System.Windows.Forms.ToolStripMenuItem miEditMarkUnmark;
        private System.Windows.Forms.ToolStripMenuItem miFileImport;
        private System.Windows.Forms.ToolStripMenuItem miFileExport;
        private System.Windows.Forms.ToolStripMenuItem miFileExportAll;
        private System.Windows.Forms.ToolStripMenuItem miFileExportSelected;
        private System.Windows.Forms.ToolStripMenuItem miFileExit;
        private System.Windows.Forms.ToolStripMenuItem miViewStayOnTop;
        private System.Windows.Forms.ToolStripMenuItem miViewMinimize;
        private System.Windows.Forms.ToolStripMenuItem miViewComposer;
        private System.Windows.Forms.ToolStripMenuItem miViewInspectors;
        private System.Windows.Forms.ToolStripMenuItem miViewTabs;
        private System.Windows.Forms.ToolStripMenuItem miViewAutoScroll;
        private System.Windows.Forms.ToolStripMenuItem miViewSquish;
        private System.Windows.Forms.ToolStripMenuItem miViewRefresh;
        private System.Windows.Forms.ToolStripMenuItem miEditCopyExchange;
        private System.Windows.Forms.ToolStripMenuItem miEditCopyURL;
        private System.Windows.Forms.ToolStripMenuItem miEditCopyHeaders;
        private System.Windows.Forms.ToolStripMenuItem miEditCopySummary;
        private System.Windows.Forms.ToolStripMenuItem miEditCopyTerseSummary;
        private System.Windows.Forms.ToolStripMenuItem miEditRemoveSelected;
        private System.Windows.Forms.ToolStripMenuItem miEditRemoveUnselected;
        private System.Windows.Forms.ToolStripMenuItem miEditRemoveAll;
        private System.Windows.Forms.StatusStrip ssStatus;
        private System.Windows.Forms.ToolStripSplitButton tssbCapture;
        private System.Windows.Forms.ToolStripMenuItem tsmiCaptureAll;
        private System.Windows.Forms.ToolStripMenuItem tsmiCaptureBrowsers;
        private System.Windows.Forms.ToolStripMenuItem tsmiCaptureNone;
        private System.Windows.Forms.ToolStripStatusLabel tslInfo;
        public System.Windows.Forms.ToolStrip tsToolbar;
        private System.Windows.Forms.ToolStripButton tsbComment;
        private System.Windows.Forms.ToolStripDropDownButton tsddbRemove;
        private System.Windows.Forms.ToolStripMenuItem tsmiRemoveAll;
        private System.Windows.Forms.ToolStripMenuItem tsmiRemoveDuplicateResponseBodies;
        private System.Windows.Forms.ToolStripMenuItem tsmiCaptureNonBrowser;
        private System.Windows.Forms.ToolStripStatusLabel tslMemory;
        private System.Windows.Forms.ToolStripStatusLabel tslSelCount;
        private System.Windows.Forms.Panel pnlTopGoldbar;
        private System.Windows.Forms.Label lblTodo;
        private System.Windows.Forms.Panel pnlLeft;
        private QuickExecBox txtQuickExec;
        private System.Windows.Forms.Panel pnlMain;
        private System.Windows.Forms.Splitter splitterMain;
        private System.Windows.Forms.TabPage pageStatistics;
        private System.Windows.Forms.TabPage pageInspectors;
        private System.Windows.Forms.TabPage pageEncore;
        private System.Windows.Forms.TabPage pageComposer;
        private System.Windows.Forms.TabPage pageLog;
        private System.Windows.Forms.RichTextBox rtbLog;
        private System.Windows.Forms.TextBox txtLogSearch;
        private System.Windows.Forms.ColumnHeader colID;
        private System.Windows.Forms.ColumnHeader colResult;
        private System.Windows.Forms.ColumnHeader colHost;
        private System.Windows.Forms.ColumnHeader colPath;
        private System.Windows.Forms.ToolStripMenuItem miViewStatistics;
        private System.Windows.Forms.ToolStripButton tsmiNameViewer;
        private System.Windows.Forms.ToolStripMenuItem miFileSaveSelected;
        private System.Windows.Forms.ToolStripMenuItem miFileSaveSelectedSAZ;
        private System.Windows.Forms.TabControl tabsRequest;
        private System.Windows.Forms.Panel pnlTamper;
        private System.Windows.Forms.TabControl tabsResponse;
        private System.Windows.Forms.Splitter splitRequestResponse;
        private System.Windows.Forms.ContextMenuStrip mnuInspectors;
        private System.Windows.Forms.ToolStripMenuItem miInspectorAbout;
        private System.Windows.Forms.ToolStripMenuItem miInspectorScreenshot;
        private System.Windows.Forms.Button btnBreakAtResponse;
        private System.Windows.Forms.Label lblBreakpointed;
        private System.Windows.Forms.Button btnRunToComplete;
        public System.Windows.Forms.ImageList imglistIcons;
        private System.Windows.Forms.ColumnHeader colMethod;
        private System.Windows.Forms.ToolStripTextBox tstxtLookup;
        public System.Windows.Forms.TabControl tabsViews;
        public ExchangeListView lvExchanges;
        private RichTextBoxV5 rtbStatistics;
        private System.Windows.Forms.ToolStripMenuItem miFileSaveRequest;
        private System.Windows.Forms.ToolStripMenuItem miFileSaveRequestFull;
        private System.Windows.Forms.ToolStripMenuItem miFileSaveRequestBody;
        private System.Windows.Forms.ToolStripMenuItem miFileSaveResponse;
        private System.Windows.Forms.ToolStripMenuItem miFileSaveResponseBody;
        private System.Windows.Forms.ToolStripMenuItem miFileSaveResponseFull;
        private System.Windows.Forms.ContextMenuStrip mnuExchange;
        private System.Windows.Forms.ToolStripMenuItem mnuExchangeCopy;
        private System.Windows.Forms.ToolStripMenuItem miExchangeCopyUrl;
        private System.Windows.Forms.ToolStripMenuItem miExchangeCopyHeaders;
        private System.Windows.Forms.ToolStripMenuItem miEditCopyForAI;
        private System.Windows.Forms.ToolStripMenuItem miHelpCheckForUpdates;
        private System.Windows.Forms.ToolStripMenuItem miRulesCustomize;
        public System.Windows.Forms.ToolStripSeparator tssBeforeExt;
        public System.Windows.Forms.ToolStripSeparator tssAfterExt;
        private System.Windows.Forms.ToolStripMenuItem tsmiRemoveImages;
        private System.Windows.Forms.ToolStripMenuItem tsmiRemoveConnects;
        private System.Windows.Forms.ToolStripMenuItem tsmiNon200Response;
        private System.Windows.Forms.ToolStripSeparator toolStripMenuItem2;
        private System.Windows.Forms.ToolStripMenuItem miEditCopyCurl;
        private System.Windows.Forms.ToolStripMenuItem miEditCopyPowerShell;
        private System.Windows.Forms.ToolStripMenuItem miEditCopyFetch;
        private System.Windows.Forms.ToolStripMenuItem miHelpViewHelp;
        private System.Windows.Forms.ToolStripSeparator toolStripMenuItem1;
        private System.Windows.Forms.ToolStripMenuItem miExchangeReplay;
        private System.Windows.Forms.ToolStripMenuItem miExchangeDiffer;
        private System.Windows.Forms.ToolStripMenuItem miExchangeProperties;
        private System.Windows.Forms.ToolStripMenuItem miReplayReplay;
        private System.Windows.Forms.ToolStripMenuItem miReplayWithComposer;
        private System.Windows.Forms.ToolStripSeparator toolStripMenuItem3;
        private System.Windows.Forms.ToolStripMenuItem miExchangeInsertSplitter;
        private System.Windows.Forms.ToolStripSeparator toolStripMenuItem4;
        private System.Windows.Forms.ToolStripMenuItem miExchangeReplayBrowser;
        private System.Windows.Forms.Panel pnlLeftBottom;
        private System.Windows.Forms.ToolStripMenuItem miReplayUnconditionally;
        private System.Windows.Forms.ToolStripMenuItem miReplayWithBreakpoint;
        private System.Windows.Forms.ToolStripSeparator toolStripMenuItem5;
        private System.Windows.Forms.ToolStripMenuItem miExchangeSelect;
        private System.Windows.Forms.ToolStripMenuItem miExchangeSelectDuplicates;
        private System.Windows.Forms.ToolStripMenuItem miExchangeSelectMatchingColumn;
        private System.Windows.Forms.ToolStripSeparator toolStripMenuItem6;
        private System.Windows.Forms.ToolStripMenuItem miExchangeCopyColumn;
        private System.Windows.Forms.ColumnHeader colScheme;
        private System.Windows.Forms.ColumnHeader colResponseSize;
        private System.Windows.Forms.ColumnHeader colMediaType;
        private System.Windows.Forms.ColumnHeader colProcess;
        private System.Windows.Forms.ColumnHeader colComments;
        private System.Windows.Forms.ToolStripLabel tslVersion;
        private System.Windows.Forms.ToolStripButton tsbScreenshot;
        private System.Windows.Forms.ToolStripButton tsbStopwatch;
        private System.Windows.Forms.ToolStripDropDownButton tsddbKeepOnly;
        private System.Windows.Forms.ToolStripButton tsbDecompress;
        private System.Windows.Forms.ToolStripMenuItem miViewTabsAboutConfig;
        private System.Windows.Forms.ToolStripMenuItem miEditCopyResponseDataURI;
        private System.Windows.Forms.ToolStripSeparator toolStripMenuItem8;
        private System.Windows.Forms.ToolStripSeparator tsmiRulesSplit1;
        private System.Windows.Forms.ToolStripMenuItem miRulesRequireAuth;
        private System.Windows.Forms.ToolStripSeparator tsmiRulesSplit2;
        private System.Windows.Forms.ToolStripMenuItem miRulesAutoDecode;
        private System.Windows.Forms.ToolStripMenuItem miRulesHideCONNECTs;
        private System.Windows.Forms.ToolStripMenuItem miRulesHideImages;
        private System.Windows.Forms.ToolStripMenuItem miRulesHosts;
        private System.Windows.Forms.ToolStripMenuItem miEditMarkGreen;
        private System.Windows.Forms.ToolStripSplitButton tsbBrowse;
        private System.Windows.Forms.ToolStripMenuItem tsbBrowseChrome;
        private System.Windows.Forms.ToolStripMenuItem tsbBrowseFirefox;
        private System.Windows.Forms.ToolStripMenuItem tsbBrowseEdge;
    }
}

