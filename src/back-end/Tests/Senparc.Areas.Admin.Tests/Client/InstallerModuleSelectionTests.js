'use strict';

const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const scriptPath = path.resolve(__dirname,
    '../../../../../src/Extensions/System/Senparc.Xncf.Installer/wwwroot/js/Installer/Pages/index.js');
let options;
const page = { textContent: '', innerHTML: '' };
const context = {
    window: { ncfInstallI18n: { failedPrefix: 'Failed:' } },
    document: {
        getElementById() { return page; },
        querySelector() { return { value: 'token' }; }
    },
    axios: {
        post() { return Promise.reject({ response: { data: '<module unavailable>' } }); }
    },
    console,
    Vue: function Vue(value) { options = value; return value; }
};

async function run() {
    vm.runInNewContext(fs.readFileSync(scriptPath, 'utf8'), context, { filename: scriptPath });
    const model = Object.assign({}, options.data, options.methods);
    model.applyOptions({
        needModelList: [
            { uid: 'required', isRequired: true, selectedByDefault: true },
            { Uid: 'optional', IsRequired: false, SelectedByDefault: false }
        ]
    });
    assert.equal(model.optionsModelList[0].isRequired, true);
    assert.equal(model.optionsModelList[1].isRequired, false);
    assert.deepEqual(Array.from(model.installOptions.needModelList), ['required']);

    model.startInstallation();
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(model.installStarted, false);
    assert.equal(page.textContent, 'Failed: <module unavailable>');
    assert.equal(page.innerHTML, '');
}

run().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
