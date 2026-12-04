function permissionJudge(value) {
    let list = JSON.parse(window.sessionStorage.getItem('saveResourceCodes'));
    if (!value.length > 0) {
        return true;
    }
    for (let item of list) {
        if (value.indexOf(item.resourceCode) > -1) {
            return true;
        }
    }
    return false;
}

Vue.directive('has', {

    inserted: function (el, binding) {
        if (!permissionJudge(binding.value)) {
            el.parentNode.removeChild(el);
        }
    }
});