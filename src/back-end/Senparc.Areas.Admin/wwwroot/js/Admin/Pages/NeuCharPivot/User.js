/* Ordinary-user Pivot draft editor. It never publishes or executes Functions. */
(function () {
    const root = document.getElementById('user-pivot-app');
    if (!root || typeof Vue === 'undefined') return;

    const token = root.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
    const saveUrl = root.dataset.saveUrl;
    const submitUrl = root.dataset.submitUrl;
    const publishUrl = root.dataset.publishUrl;
    const previewUrl = root.dataset.previewUrl;

    new Vue({
        el: root,
        data: {
            pageKey: '',
            title: '',
            text: '',
            revision: 0,
            saving: false,
            submitting: false,
            publishing: false,
            previewing: false,
            pagesLoading: false,
            pages: [],
            labels: {
                revision: root.dataset.revision || 'Revision',
                published: root.dataset.published || 'Published',
                unpublished: root.dataset.unpublished || 'Unpublished'
            },
            functionCatalog: [],
            functionSelection: '',
            functionNodes: [],
            message: '',
            previewVisible: false,
            previewNodes: []
        },
        created() {
            this.loadPages();
            this.loadCapabilities();
        },
        methods: {
            async loadCapabilities() {
                try {
                    const response = await fetch('?handler=Capabilities', {
                        credentials: 'same-origin'
                    });
                    const body = await response.json();
                    if (body.success) this.functionCatalog = body.data || [];
                } catch (error) {
                    this.functionCatalog = [];
                }
            },
            addFunction() {
                const fn = this.functionCatalog.find(item =>
                    item.moduleUid + '|' + item.functionKey === this.functionSelection);
                if (!fn || this.functionNodes.some(item =>
                    item.moduleUid === fn.moduleUid && item.functionKey === fn.functionKey)) return;
                this.functionNodes.push({
                    id: 'function-' + Date.now() + '-' + this.functionNodes.length,
                    moduleUid: fn.moduleUid,
                    functionKey: fn.functionKey,
                    name: fn.name
                });
                this.functionSelection = '';
            },
            removeFunction(id) {
                this.functionNodes = this.functionNodes.filter(item => item.id !== id);
            },
            async loadPages() {
                this.pagesLoading = true;
                try {
                    const response = await fetch('?handler=List', {
                        credentials: 'same-origin'
                    });
                    const body = await response.json();
                    if (!body.success) throw new Error(body.errorMessage || 'load failed');
                    this.pages = body.data || [];
                } catch (error) {
                    this.$message.error(error.message || 'load failed');
                } finally {
                    this.pagesLoading = false;
                }
            },
            async loadPage(page) {
                try {
                    const query = '?handler=Draft&pageKey='
                        + encodeURIComponent(page.pageKey)
                        + '&revision=' + encodeURIComponent(page.currentRevision);
                    const response = await fetch(query, {
                        credentials: 'same-origin'
                    });
                    const body = await response.json();
                    if (!body.success) throw new Error(body.errorMessage || 'load failed');
                    const definition = JSON.parse(body.data.definitionJson || '{}');
                    this.pageKey = body.data.pageKey || '';
                    this.title = body.data.name || definition.title || '';
                    this.revision = Number(body.data.revision || 0);
                    const textNode = (definition.nodes || []).find(node => node.type === 'Text');
                    this.text = textNode ? String(textNode.text || '') : '';
                    this.functionNodes = (definition.nodes || [])
                        .filter(node => node.type === 'Function')
                        .map(node => ({
                            id: node.id,
                            moduleUid: node.moduleUid,
                            functionKey: node.functionKey,
                            name: node.functionKey
                        }));
                    this.previewVisible = false;
                    this.$message.success(root.dataset.loaded || 'Page draft loaded');
                } catch (error) {
                    this.$message.error(error.message || 'load failed');
                }
            },
            definition() {
                return JSON.stringify({
                    pageKey: this.pageKey.trim(),
                    title: this.title.trim(),
                    tenantId: Number(root.dataset.tenantId || 0),
                    ownerId: Number(root.dataset.userId || 0),
                    parameters: [],
                    nodes: [
                        ...(this.text.trim()
                            ? [{ id: 'text-1', type: 'Text', text: this.text.trim(), children: [] }]
                            : []),
                        ...this.functionNodes.map(node => ({
                            id: node.id,
                            type: 'Function',
                            moduleUid: node.moduleUid,
                            functionKey: node.functionKey,
                            requiredScope: ['Tenant'],
                            bindings: {},
                            children: []
                        }))
                    ]
                });
            },
            async save() {
                if (!this.pageKey.trim() || !this.title.trim()) {
                    this.$message.warning(root.dataset.draftRequired || 'Page key and title are required.');
                    return;
                }
                this.saving = true;
                try {
                    const response = await fetch(saveUrl, {
                        method: 'POST',
                        credentials: 'same-origin',
                        headers: {
                            'Content-Type': 'application/json',
                            'RequestVerificationToken': token
                        },
                        body: JSON.stringify({ definitionJson: this.definition() })
                    });
                    const body = await response.json();
                    if (!body.success) throw new Error(body.errorMessage || 'save failed');
                    this.revision = body.data.revision;
                    this.message = body.data.message;
                    await this.loadPages();
                    this.$message.success(this.message);
                } catch (error) {
                    this.$message.error(error.message || 'save failed');
                } finally {
                    this.saving = false;
                }
            },
            async preview() {
                if (!this.revision) {
                    this.$message.warning(root.dataset.previewRequired || 'Save a draft first.');
                    return;
                }
                this.previewing = true;
                try {
                    const query = '?pageKey=' + encodeURIComponent(this.pageKey.trim())
                        + '&revision=' + encodeURIComponent(this.revision);
                    const response = await fetch(previewUrl + query, {
                        credentials: 'same-origin'
                    });
                    const body = await response.json();
                    if (!body.success) throw new Error(body.errorMessage || 'preview failed');
                    this.previewNodes = body.data.nodes || [];
                    this.previewVisible = true;
                } catch (error) {
                    this.$message.error(error.message || 'preview failed');
                } finally {
                    this.previewing = false;
                }
            },
            async submitForReview() {
                if (!this.revision) {
                    this.$message.warning(root.dataset.submitRequired || 'Save a draft first.');
                    return;
                }
                this.submitting = true;
                try {
                    const query = submitUrl
                        + '?pageKey=' + encodeURIComponent(this.pageKey.trim())
                        + '&revision=' + encodeURIComponent(this.revision);
                    const response = await fetch(query, {
                        method: 'POST',
                        credentials: 'same-origin',
                        headers: { 'RequestVerificationToken': token }
                    });
                    const body = await response.json();
                    if (!body.success) throw new Error(body.errorMessage || 'submit failed');
                    this.message = body.data.message;
                    await this.loadPages();
                    this.$message.success(this.message);
                } catch (error) {
                    this.$message.error(error.message || 'submit failed');
                } finally {
                    this.submitting = false;
                }
            },
            async publishApproved() {
                if (!this.revision) {
                    this.$message.warning(root.dataset.submitRequired || 'Save a draft first.');
                    return;
                }
                this.publishing = true;
                try {
                    const query = publishUrl
                        + '?pageKey=' + encodeURIComponent(this.pageKey.trim())
                        + '&revision=' + encodeURIComponent(this.revision);
                    const response = await fetch(query, {
                        method: 'POST',
                        credentials: 'same-origin',
                        headers: { 'RequestVerificationToken': token }
                    });
                    const body = await response.json();
                    if (!body.success) throw new Error(body.errorMessage || 'publish failed');
                    this.message = body.data.message;
                    await this.loadPages();
                    this.$message.success(this.message);
                } catch (error) {
                    this.$message.error(error.message || 'publish failed');
                } finally {
                    this.publishing = false;
                }
            },
            clearDraft() {
                this.pageKey = '';
                this.title = '';
                this.text = '';
                this.functionSelection = '';
                this.functionNodes = [];
                this.revision = 0;
                this.message = '';
                this.previewVisible = false;
                this.previewNodes = [];
            }
        }
    });
})();
