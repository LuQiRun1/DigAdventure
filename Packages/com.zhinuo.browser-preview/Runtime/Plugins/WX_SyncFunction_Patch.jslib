mergeInto(LibraryManager.library, {
  WX_SyncFunction_tnnt: function (functionName, returnType, param1, param2, param3) {
    var res = '';
    if (typeof window !== 'undefined' && window.WXWASMSDK && typeof window.WXWASMSDK.WX_SyncFunction_tnnt === 'function') {
      var readStr = typeof _WXPointer_stringify_adaptor === 'function' ? _WXPointer_stringify_adaptor : UTF8ToString;
      res = window.WXWASMSDK.WX_SyncFunction_tnnt(readStr(functionName), readStr(returnType), param1, param2, param3) || '';
    }
    var bufferSize = lengthBytesUTF8(res) + 1;
    var buffer = _malloc(bufferSize);
    stringToUTF8(res, buffer, bufferSize);
    return buffer;
  },
});
