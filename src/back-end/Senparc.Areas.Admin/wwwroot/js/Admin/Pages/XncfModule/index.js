var app = new Vue({
  el: "#app",
  data() {
    return {
      newTableData: [],
      oldTableData: [],
      updatedTableData: [],
      activeTab: 'new',
      selectedNewModules: [],
      selectedUpdatedModules: [],
      selectedInstalledModules: [],
      isExtend: false,
      handlerText: "",
      handlerTips: "",
      newData: {},
      oldData: {
        state: {
          0: ncfT('Xncf.Close'),
          1: ncfT('Xncf.Open'),
          2: ncfT('Xncf.NewModules'),
          3: ncfT('Xncf.StatusPendingReview')
        }
      },
      newTableSearch: '',
      oldTableSearch: '',
      oldTableStatusFilter: '',
      updatedTableSearch: '',
      batchInstall: {
        loading: false,
        resultVisible: false,
        result: null
      },
      batchState: {
        loading: false,
        resultVisible: false,
        result: null
      },
      batchUpdate: {
        loading: false,
        resultVisible: false,
        result: null
      }
    };
  },
  computed: {
    filteredNewTableData() {
      const keyword = this.newTableSearch.trim().toLocaleLowerCase();
      return this.newTableData.filter(item =>
        !keyword ||
        [item.name, item.menuName, item.uid, item.version]
          .some(value => String(value || '').toLocaleLowerCase().includes(keyword)));
    },
    filteredOldTableData() {
      const keyword = this.oldTableSearch.trim().toLocaleLowerCase();
      return this.oldTableData.filter(item => {
        const matchesKeyword = !keyword || [
          item.xncfModule && item.xncfModule.name,
          item.xncfModule && item.xncfModule.menuName,
          item.xncfModule && item.xncfModule.uid,
          item.xncfModule && item.xncfModule.version,
          item.availableVersion
        ].some(value => String(value || '').toLocaleLowerCase().includes(keyword));
        const matchesStatus = !this.oldTableStatusFilter ||
          (this.oldTableStatusFilter === 'update-available'
            ? item.hasUpdate
            : item.statusCode === this.oldTableStatusFilter);
        return matchesKeyword && matchesStatus;
      });
    },
    filteredUpdatedTableData() {
      const keyword = this.updatedTableSearch.trim().toLocaleLowerCase();
      if (!keyword) {
        return this.updatedTableData;
      }
      return this.updatedTableData.filter(item =>
        [item.name, item.menuName, item.uid, item.version]
          .some(value => String(value || '').toLocaleLowerCase().includes(keyword)));
    }
  },
  watch: {
    'isExtend': {
      handler: function (val, oldVal) {
        this.handlerText = val ? ncfT('Xncf.EnableManager') : ncfT('Xncf.HideManager');
        this.handlerTips = val ? ncfT('Xncf.EnableManagerConfirm') : ncfT('Xncf.HideManagerConfirm');
      },
      immediate: true
    }
  },
  created: function () {
    this.activeTab = this.getRequestedTab();
    this.getList();
  },
  methods: {
    // get
    async getList() {
      const [oldTableData, newTableData, updatedTableData] = await Promise.all([
        service.get('/Admin/XncfModule/Index?handler=Mofules'),
        service.get('/Admin/XncfModule/Index?handler=UnMofules'),
        service.get('/Admin/XncfModule/Index?handler=UpdatedMofules')
      ]);
      this.oldTableData = oldTableData.data.data.result;

      this.isExtend = oldTableData.data.data.hideModuleManager;
      this.newTableData = newTableData.data.data;
      this.updatedTableData = updatedTableData.data.data;
      this.selectedNewModules = [];
      this.selectedUpdatedModules = [];
      this.selectedInstalledModules = [];
      if (this.$refs.updatedModulesTable) {
        this.$refs.updatedModulesTable.clearSelection();
      }
      if (this.$refs.newModulesTable) {
        this.$refs.newModulesTable.clearSelection();
      }
      if (this.$refs.installedModulesTable) {
        this.$refs.installedModulesTable.clearSelection();
      }
    },
    getRequestedTab() {
      const requestedTab = new URLSearchParams(window.location.search).get('tab');
      return ['new', 'installed', 'updates'].includes(requestedTab) ? requestedTab : 'new';
    },
    handleTabClick(tab) {
      const tabName = tab && tab.name ? tab.name : this.activeTab;
      const url = new URL(window.location.href);
      url.searchParams.set('tab', tabName);
      window.history.replaceState(null, '', url.pathname + url.search + url.hash);
    },

    async handleSwitch() {
      await service.post('/Admin/XncfModule/Index?handler=HideManager');
      this.isExtend = !this.isExtend;
      window.location.href = "/Admin/Index";
    },

    async handleInstall(index, row) {
      this.selectedNewModules = [row];
      if (this.$refs.newModulesTable) {
        this.$refs.newModulesTable.clearSelection();
        this.$refs.newModulesTable.toggleRowSelection(row, true);
      }
      await this.confirmBatchInstall();
    },
    handleNewSelectionChange(selection) {
      this.selectedNewModules = selection;
    },
    async confirmBatchInstall() {
      if (this.selectedNewModules.length === 0) {
        this.$message.warning(ncfT('Xncf.BatchInstall.SelectAtLeastOne'));
        return;
      }

      try {
        await this.$confirm(
          ncfT('Xncf.BatchInstall.Confirm', this.selectedNewModules.length),
          ncfT('Xncf.BatchInstall.Title'),
          {
            confirmButtonText: ncfT('Common.确认'),
            cancelButtonText: ncfT('Common.取消'),
            type: 'warning'
          });
      } catch (error) {
        return;
      }

      await this.handleBatchInstallAndEnable();
    },
    async handleBatchInstallAndEnable() {
      this.batchInstall.loading = true;
      try {
        const response = await service.post(
          '/Admin/XncfModule/Index?handler=BatchInstallAndEnable',
          { uids: this.selectedNewModules.map(item => item.uid) },
          { customAlert: true }
        );
        const result = response && response.data ? response.data.data : null;
        if (!result || !Array.isArray(result.items)) {
          throw new Error(ncfT('Xncf.BatchInstall.NoResult'));
        }

        this.batchInstall.result = result;
        this.batchInstall.resultVisible = true;
        try {
          await this.getList();
          await window.ncfRefreshAdminMenu();
        } catch (refreshError) {
          console.error(ncfT('Xncf.BatchUpdate.RefreshFailed'), refreshError);
          this.$message.warning(ncfT('Xncf.BatchUpdate.RefreshFailed'));
        }
      } catch (error) {
        console.error(ncfT('Xncf.BatchInstall.RequestFailed'), error);
        this.$message.error(error.message || ncfT('Xncf.BatchInstall.RequestFailed'));
      } finally {
        this.batchInstall.loading = false;
      }
    },
    handleUpdatedSelectionChange(selection) {
      this.selectedUpdatedModules = selection;
    },
    handleInstalledSelectionChange(selection) {
      this.selectedInstalledModules = selection;
    },
    isModuleSelectable(row) {
      return !!(row && row.xncfRegister);
    },
    moduleStatusLabel(statusCode) {
      const labels = {
        enabled: 'Xncf.Open',
        disabled: 'Xncf.Close',
        'update-available': 'Xncf.StatusUpdateAvailable',
        'pending-review': 'Xncf.StatusPendingReview',
        abnormal: 'Xncf.StatusAbnormal'
      };
      return ncfT(labels[statusCode] || 'Xncf.StatusAbnormal');
    },
    moduleStatusTagType(statusCode) {
      const types = {
        enabled: 'success',
        disabled: 'info',
        'update-available': 'warning',
        'pending-review': 'warning',
        abnormal: 'danger'
      };
      return types[statusCode] || 'danger';
    },
    async confirmBatchState(enabled) {
      if (this.selectedInstalledModules.length === 0) {
        this.$message.warning(ncfT('Xncf.BatchState.SelectAtLeastOne'));
        return;
      }

      try {
        await this.$confirm(
          ncfT(
            enabled ? 'Xncf.BatchState.EnableConfirm' : 'Xncf.BatchState.DisableConfirm',
            this.selectedInstalledModules.length),
          ncfT('Xncf.BatchState.Title'),
          {
            confirmButtonText: ncfT('Common.确认'),
            cancelButtonText: ncfT('Common.取消'),
            type: 'warning'
          });
      } catch (error) {
        return;
      }

      await this.handleBatchState(enabled);
    },
    async handleBatchState(enabled) {
      this.batchState.loading = true;
      try {
        const response = await service.post(
          '/Admin/XncfModule/Index?handler=BatchSetState',
          {
            uids: this.selectedInstalledModules.map(item => item.xncfModule.uid),
            enabled: enabled
          },
          { customAlert: true }
        );
        const result = response && response.data ? response.data.data : null;
        if (!result || !Array.isArray(result.items)) {
          throw new Error(ncfT('Xncf.BatchState.NoResult'));
        }

        this.batchState.result = result;
        this.batchState.resultVisible = true;
        try {
          await this.getList();
          await window.ncfRefreshAdminMenu();
        } catch (refreshError) {
          console.error(ncfT('Xncf.BatchUpdate.RefreshFailed'), refreshError);
          this.$message.warning(ncfT('Xncf.BatchUpdate.RefreshFailed'));
        }
      } catch (error) {
        console.error(ncfT('Xncf.BatchState.RequestFailed'), error);
        this.$message.error(error.message || ncfT('Xncf.BatchState.RequestFailed'));
      } finally {
        this.batchState.loading = false;
      }
    },
    openModuleManagementChat() {
      const initialMessage = '/manage-modules ';
      window.location.href =
        `/Admin/NeuCharChat/Chat?initialMessage=${encodeURIComponent(initialMessage)}&typeInitialMessage=1`;
    },
    async handleSingleUpdate(row) {
      this.selectedUpdatedModules = [row];
      if (this.$refs.updatedModulesTable) {
        this.$refs.updatedModulesTable.clearSelection();
        this.$refs.updatedModulesTable.toggleRowSelection(row, true);
      }
      await this.confirmBatchUpdate();
    },
    async confirmBatchUpdate() {
      if (this.selectedUpdatedModules.length === 0) {
        this.$message.warning(ncfT('Xncf.BatchUpdate.SelectAtLeastOne'));
        return;
      }

      try {
        await this.$confirm(
          ncfT('Xncf.BatchUpdate.Confirm', this.selectedUpdatedModules.length),
          ncfT('Xncf.BatchUpdate.Title'),
          {
            confirmButtonText: ncfT('Common.确认'),
            cancelButtonText: ncfT('Common.取消'),
            type: 'warning'
          });
      } catch (error) {
        return;
      }

      await this.handleBatchUpdateAndEnable();
    },
    async handleBatchUpdateAndEnable() {
      const uids = this.selectedUpdatedModules.map(item => item.uid);
      this.batchUpdate.loading = true;
      try {
        const response = await service.post(
          '/Admin/XncfModule/Index?handler=BatchUpdateAndEnable',
          { uids: uids },
          { customAlert: true }
        );
        const result = response && response.data ? response.data.data : null;
        if (!result || !Array.isArray(result.items)) {
          throw new Error(ncfT('Xncf.BatchUpdate.NoResult'));
        }

        this.batchUpdate.result = result;
        this.batchUpdate.resultVisible = true;
        try {
          await this.getList();
          await window.ncfRefreshAdminMenu();
        } catch (refreshError) {
          console.error(ncfT('Xncf.BatchUpdate.RefreshFailed'), refreshError);
          this.$message.warning(ncfT('Xncf.BatchUpdate.RefreshFailed'));
        }
      } catch (error) {
        console.error(ncfT('Xncf.BatchUpdate.RequestFailed'), error);
        this.$message.error(error.message || ncfT('Xncf.BatchUpdate.RequestFailed'));
      } finally {
        this.batchUpdate.loading = false;
      }
    },

    handleHandle(index, row) {
      window.location.href = "/Admin/XncfModule/Start/?uid=" + row.xncfRegister.uid;
    },

    handleIndex(index, row) {
      window.location.href = row.xncfRegister.homeUrl;
    }
  }
});
