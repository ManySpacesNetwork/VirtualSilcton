// Bridge from Unity to the ConnectedSpaces player page (player.html), which exposes
// window.ConnectedSpacesBridge and forwards events to the ConnectedSpaces portal.
// Called from Assets/Scripts/ConnectedSpacesBridge.cs.
mergeInto(LibraryManager.library, {

    CS_Emit: function (typePtr, payloadPtr) {
        var eventType = UTF8ToString(typePtr);
        var jsonText = UTF8ToString(payloadPtr);
        var payload;
        try { payload = JSON.parse(jsonText); }
        catch (e) { payload = { raw: jsonText }; }
        try {
            if (window.ConnectedSpacesBridge) {
                window.ConnectedSpacesBridge.emit(eventType, payload);
            }
        } catch (e) {
            console.warn('ConnectedSpaces bridge emit failed', e);
        }
    }

});
