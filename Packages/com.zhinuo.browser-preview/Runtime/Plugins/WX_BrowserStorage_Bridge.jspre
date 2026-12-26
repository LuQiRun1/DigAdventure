(function () {
  if (typeof window === 'undefined' || window.WXWASMSDK) {
    return;
  }

  var PREFIX = 'wx_playerprefs_';
  var memoryFallback = Object.create(null);

  function getStorage() {
    try {
      return window.localStorage;
    } catch (e) {
      return null;
    }
  }

  function readRaw(key) {
    var storage = getStorage();
    var fullKey = PREFIX + key;
    if (storage) {
      try {
        return storage.getItem(fullKey);
      } catch (e) {}
    }
    return Object.prototype.hasOwnProperty.call(memoryFallback, fullKey)
      ? memoryFallback[fullKey]
      : null;
  }

  function writeRaw(key, value) {
    var str = String(value);
    var fullKey = PREFIX + key;
    memoryFallback[fullKey] = str;
    var storage = getStorage();
    if (storage) {
      try {
        storage.setItem(fullKey, str);
      } catch (e) {}
    }
  }

  window.WXWASMSDK = {
    WXStorageSetIntSync: function (key, value) {
      writeRaw(key, value | 0);
    },
    WXStorageGetIntSync: function (key, defaultValue) {
      var raw = readRaw(key);
      if (raw === null) return defaultValue;
      var parsed = parseInt(raw, 10);
      return isNaN(parsed) ? defaultValue : parsed;
    },
    WXStorageSetFloatSync: function (key, value) {
      writeRaw(key, Number(value));
    },
    WXStorageGetFloatSync: function (key, defaultValue) {
      var raw = readRaw(key);
      if (raw === null) return defaultValue;
      var parsed = parseFloat(raw);
      return isNaN(parsed) ? defaultValue : parsed;
    },
    WXStorageSetStringSync: function (key, value) {
      writeRaw(key, value == null ? '' : value);
    },
    WXStorageGetStringSync: function (key, defaultValue) {
      var raw = readRaw(key);
      return raw === null ? defaultValue : raw;
    },
    WXStorageDeleteAllSync: function () {
      memoryFallback = Object.create(null);
      var storage = getStorage();
      if (storage) {
        try {
          for (var i = storage.length - 1; i >= 0; i--) {
            var k = storage.key(i);
            if (k && k.indexOf(PREFIX) === 0) {
              storage.removeItem(k);
            }
          }
        } catch (e) {}
      }
    },
    WXStorageDeleteKeySync: function (key) {
      var fullKey = PREFIX + key;
      delete memoryFallback[fullKey];
      var storage = getStorage();
      if (storage) {
        try {
          storage.removeItem(fullKey);
        } catch (e) {}
      }
    },
    WXStorageHasKeySync: function (key) {
      return readRaw(key) !== null;
    },
    WXHideLoadingPage: function () {},
  };
})();
