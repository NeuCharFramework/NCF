'use strict';

const assert = require('assert');
const fs = require('fs');
const path = require('path');
const vm = require('vm');

const scriptPath = path.resolve(
    __dirname,
    '../../../../../src/Extensions/Senparc.Xncf.NeuCharChat/wwwroot/js/Admin/Pages/NeuCharChat/Chat.js');
let options;
let openedAdminPage = '';
const sandbox = {
    URLSearchParams,
    Vue: function (value) { options = value; },
    window: {
        ChatLauncherMixin: {},
        INITIAL_DATA: {},
        innerWidth: 1440,
        innerHeight: 500,
        URLSearchParams,
        parent: {
            ncfOpenAdminPage(url) {
                openedAdminPage = url;
                return true;
            }
        }
    },
    ncfT(key) { return key; },
    document: {
        addEventListener() {},
        removeEventListener() {},
        body: { classList: { add() {}, remove() {} } },
        querySelector() { return null; }
    },
    getComputedStyle() { return { getPropertyValue() { return '360px'; } }; },
    service: { get: async () => ({ data: { data: { options: [] } } }) },
    console,
    setTimeout,
    clearTimeout
};
vm.runInNewContext(fs.readFileSync(scriptPath, 'utf8'), sandbox, { filename: scriptPath });

const app = options.data();
Object.entries(options.methods).forEach(([name, method]) => { app[name] = method.bind(app); });
app.$nextTick = callback => callback();
app.$message = { error() {}, success() {}, info() {} };
app.$refs = {
    promptLauncherInput: {
        $el: { closest() { return null; }, querySelector() { return null; } }
    }
};
app.chatCommandSuggestions = [{
    command: '/run-agent-group',
    label: 'Run an Agent group',
    hint: 'Choose a group',
    moduleName: 'Agents',
    accentColor: '#6374d7',
    parameters: [{
        name: 'group',
        label: 'Agent group',
        hint: 'Choose an enabled group',
        placeholder: 'ChatGroupID',
        prefix: '--group=',
        required: false,
        isPositional: false,
        allowFreeform: true,
        hasOptionsProvider: false,
        options: [
            { value: '12', label: 'Support Team', description: 'Handles support requests' },
            { value: '27', label: 'Research Team', description: 'Performs research' }
        ]
    }]
}];

const coreSuggestions = [{
    command: '/mode',
    label: 'Switch mode',
    hint: 'Mode',
    values: [],
    parameters: []
}];
app.chatCommandSuggestions = coreSuggestions.concat(app.chatCommandSuggestions);

app.chatInputText = '/mode';
app.chatCommandMenuOpen = true;
app.chatCommandActiveIndex = 0;
const enter = { key: 'Enter', preventDefault() { this.defaultPrevented = true; } };
assert.strictEqual(app.handleSlashCommandKeydown(enter, 'chatInputText'), true);
assert.strictEqual(app.launcherChatMode, 'simple', 'Selecting a built-in mode must execute it immediately.');
assert.strictEqual(app.chatInputText, '');

app.chatInputText = '/run-agent-group';
let choices = app.slashCommandOptions('chatInputText');
assert.strictEqual(choices.length, 2, 'An exact command must immediately show its first parameter choices.');
assert.strictEqual(choices[0].displayValue, '--group=12');

const highlighted = app.highlightSlashCommandText('Research Team', 'search');
assert.strictEqual(highlighted, 'Re<mark>search</mark> Team');
assert.strictEqual(
    app.highlightSlashCommandText('<Research>', 'Research'),
    '&lt;<mark>Research</mark>&gt;',
    'Highlighted module data must remain HTML-escaped.');

app.chatCommandMenuOpen = true;
app.chatCommandActiveIndex = 1;
const tab = { key: 'Tab', preventDefault() { this.defaultPrevented = true; } };
assert.strictEqual(app.handleSlashCommandKeydown(tab, 'chatInputText'), true);
assert.strictEqual(app.chatInputText, '/run-agent-group --group=27 ');
assert.strictEqual(tab.defaultPrevented, true);

app.chatInputText = '/run-agent-group';
app.chatCommandActiveIndex = 0;
app.chatCommandMenuOpen = true;
const number = { key: '1', altKey: false, preventDefault() { this.defaultPrevented = true; } };
assert.strictEqual(app.handleSlashCommandKeydown(number, 'chatInputText'), true);
assert.strictEqual(app.chatInputText, '/run-agent-group --group=12 ');

app.chatCommandMenuOpen = false;
app.chatInputText = '/run-agent-group';
options.watch.chatInputText.call(app, '/run-agent-group');
assert.strictEqual(app.chatCommandMenuOpen, true, 'Programmatic footer typing must refresh the command popover.');

app.chatCommandMenuOpen = true;
app.$refs.promptLauncherInput.$el.closest = () => ({
    getBoundingClientRect() { return { top: 40, bottom: 320 }; }
});
app.positionSlashCommandPopover('chatInputText');
assert.strictEqual(app.chatCommandPopoverBelow, true, 'Limited space above the input must flip the popover below.');
assert.ok(app.chatCommandPopoverMaxHeight <= 162, 'Popover height must respect the available space below.');

const page = fs.readFileSync(path.resolve(
    __dirname,
    '../../../../../src/Extensions/Senparc.Xncf.NeuCharChat/Areas/Admin/Pages/NeuCharChat/Chat.cshtml'),
'utf8');
const styles = fs.readFileSync(path.resolve(
    __dirname,
    '../../../../../src/Extensions/Senparc.Xncf.NeuCharChat/wwwroot/css/Admin/Pages/NeuCharChat/ChatLauncher.css'),
'utf8');
assert.ok(page.includes(":class=\"{ 'is-below': chatCommandPopoverBelow }\""));
assert.ok(styles.includes('overflow: visible;'), 'The launcher card must not clip the adaptive popover.');

app.workspaceArtifactExpandedMessages = {};
app.$set = (target, key, value) => { target[key] = value; };
const changedMessage = {
    id: 9,
    attachments: [
        { relativePath: 'src/a.cs', isWorkspaceArtifact: true, changeType: 'created' },
        { relativePath: 'src/b.cs', isWorkspaceArtifact: true, changeType: 'changed' },
        { relativePath: 'src/c.cs', isWorkspaceArtifact: true, changeType: 'changed' },
        { relativePath: 'src/d.cs', isWorkspaceArtifact: true, changeType: 'deleted' }
    ]
};
assert.deepStrictEqual(
    JSON.parse(JSON.stringify(app.workspaceArtifactStats(changedMessage))),
    { total: 4, created: 1, changed: 2, deleted: 1 });
assert.strictEqual(app.workspaceArtifactsExpanded(changedMessage), false);
app.toggleWorkspaceArtifacts(changedMessage);
assert.strictEqual(app.workspaceArtifactsExpanded(changedMessage), true);
assert.deepStrictEqual(
    JSON.parse(JSON.stringify(app.workspaceArtifactStats({
        attachments: [{ relativePath: 'src/legacy.cs', changeType: 'added', isWorkspaceArtifact: true }]
    }))),
    { total: 1, created: 1, changed: 0, deleted: 0 });
app.openMessageAttachmentAction({
    actionType: 'agents-task',
    actionTargetId: 42,
    name: 'Support Group'
});
assert.ok(openedAdminPage.endsWith('#tab=third&taskId=42'), 'Agent task actions must reuse or open an Admin tab.');
const previewAction = { actionType: 'agents-task', actionTargetId: 42, name: 'Support Group' };
app.openAgentTaskPreview(previewAction);
assert.strictEqual(app.agentTaskPreviewVisible, true);
assert.strictEqual(app.agentTaskPreviewAction, previewAction);
assert.ok(
    app.agentTaskUrl(previewAction, true).includes('?embedded=1&ncfTab=1&preview=1#tab=third&taskId=42'),
    'Live preview must embed the real Agents Manager task page so stream and HIL UI remain available.');
const workflowAction = {
    actionType: 'workflow-run',
    actionOwnerId: 1027,
    actionTarget: '00112233445566778899aabbccddeeff',
    name: 'Release Workflow'
};
assert.ok(
    app.agentTaskUrl(workflowAction, true).includes(
        '/Admin/NeuCharWorkflow/Index?workflowId=1027&runId=00112233445566778899aabbccddeeff&embedded=1&ncfTab=1&preview=1'),
    'Workflow runs must open the live Workflow execution page with native HIL UI.');

const agentsEntry = fs.readFileSync(path.resolve(
    __dirname,
    '../../../../../src/Extensions/Senparc.Xncf.AgentsManager/wwwroot/js/AgentsManager/index.js'),
'utf8');
assert.ok(agentsEntry.includes("agents-manager-chat-preview"),
    'Agents task preview must tag the embedded page so unrelated navigation can be hidden.');

app.currentSessionId = 7;
app.chatCommandMenuOpen = false;
app.agentTaskPreviewVisible = false;
app.agentTaskPreviewAction = null;
const liveMessages = [];
app.sessionRuns[7] = {
    messages: liveMessages,
    liveTrajectoryId: 0,
    liveTrajectoryEvents: [],
    livePendingApprovals: []
};
app.handleLiveStreamEvent('async-action', {
    action: {
        actionType: 'agents-task',
        target: '42',
        ownerId: 0,
        name: 'Support Group'
    },
    actionState: {
        status: 'running',
        message: 'Task is running',
        isTerminal: false
    }
}, 'temp-1', 7);
assert.strictEqual(app.agentTaskPreviewVisible, true,
    'An async action must open preview before the assistant turn finishes.');
assert.strictEqual(app.sessionRuns[7].liveStatusText, '后台任务运行中…',
    'The chat stream must remain visibly active while the external task runs.');

app.finishActiveTask = () => {};
app.handleLiveStreamEvent('assistant-message', {
    id: 123,
    roleType: 1,
    content: '任务已创建。',
    attachments: [previewAction]
}, 'temp-1', 7);
assert.strictEqual(app.agentTaskPreviewVisible, true,
    'A completed chat tool response containing an Agent task must automatically open live preview.');

console.log('AdminChat slash command tests passed.');
