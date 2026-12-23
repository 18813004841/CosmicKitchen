// The SDK storage wrapper queues writes. Finish the native write before returning to Unity.
mergeInto(LibraryManager.library, {
    CKReadProgress: function (key) {
        try {
            var data = wx.getStorageSync(UTF8ToString(key));
            if (typeof data !== 'string') return 0;
            var size = lengthBytesUTF8(data) + 1;
            var buffer = _malloc(size);
            stringToUTF8(data, buffer, size);
            return buffer;
        } catch (error) {
            console.error('CKReadProgress', error);
            return 0;
        }
    },
    CKWriteProgress: function (key, data) {
        try {
            wx.setStorageSync(UTF8ToString(key), UTF8ToString(data));
            return 1;
        } catch (error) {
            console.error('CKWriteProgress', error);
            return 0;
        }
    },

    // Match FriendBoard.cs. Keep the shared canvas out of Unity's WebGL texture loop.
    CKFriendBoard: function (action, score, x, y, width, height, today, day) {
        var context = Module.ckFriendContext;
        var canvas;
        try {
            if (action === 2) {
                if (!context) return 1;
                canvas = context.canvas;
                if (canvas.style) canvas.style.top = '9999px';
                context.postMessage({type: 'WXDestroy'});
                return 1;
            }
            if (!context) {
                // The bundled SDK disables screenCanvas on desktop due to touch handling.
                var platform = (wx.getDeviceInfo ? wx.getDeviceInfo() : wx.getSystemInfoSync()).platform;
                var desktop = platform === 'windows' || platform === 'mac';
                context = wx.getOpenDataContext({sharedCanvasMode: desktop ? 'offscreenCanvas' : 'screenCanvas'});
                canvas = context.canvas;
                if (canvas.style) canvas.style.top = '9999px';
                Module.ckFriendContext = context;
            }
            context.postMessage({type: 'revenue', score: score, today: today, day: day});
            if (action === 0) return 1;
            canvas = context.canvas;
            if (!canvas.style) return 0;
            var info = wx.getWindowInfo ? wx.getWindowInfo() : wx.getSystemInfoSync();
            // Unity may render at a lower resolution than the device. Use window CSS pixels
            // for both placement and touch input, independently of the backing buffer.
            var w = width * info.windowWidth, h = height * info.windowHeight;
            var left = x * info.windowWidth, top = y * info.windowHeight;
            if (!(w > 0 && h > 0)) return 0;
            canvas.width = 1200;
            canvas.height = 1560;
            canvas.style.left = left + 'px';
            canvas.style.width = w + 'px';
            canvas.style.height = h + 'px';
            context.postMessage({type: 'WXRender', x: left, y: top, width: w, height: h, devicePixelRatio: 1});
            canvas.style.top = top + 'px';
            return 1;
        } catch (error) {
            console.warn('CKFriendBoard', action, error);
            return 0;
        }
    }
});
