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

    CKRankSave: function (saveId) {
        Module.ckRankSave = UTF8ToString(saveId);
    },
    // Only the desktop path copies the shared canvas, on demand while visible.
    CKCopyFriendBoard: function (id) {
        if (!Module.ckDesktop || !Module.ckFriendContext) return 0;
        try {
            var gl = GLctx, texture = GL.textures[id];
            if (!texture) return 0;
            var previous = gl.getParameter(gl.TEXTURE_BINDING_2D);
            var flip = gl.getParameter(gl.UNPACK_FLIP_Y_WEBGL);
            try {
                gl.bindTexture(gl.TEXTURE_2D, texture);
                if (flip) gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, false);
                gl.texSubImage2D(gl.TEXTURE_2D, 0, 0, 0, gl.RGBA, gl.UNSIGNED_BYTE, Module.ckFriendContext.canvas);
            } finally {
                if (flip) gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true);
                gl.bindTexture(gl.TEXTURE_2D, previous);
            }
            return 1;
        } catch (error) {
            console.warn('CKCopyFriendBoard', error);
            return 0;
        }
    },
    CKFriendBoard: function (action, score, x, y, width, height, today, day, stolen) {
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
                var desktop = platform === 'windows' || platform === 'mac' || platform === 'win32' || platform === 'darwin';
                Module.ckDesktop = desktop;
                context = wx.getOpenDataContext({sharedCanvasMode: desktop ? 'offscreenCanvas' : 'screenCanvas'});
                canvas = context.canvas;
                if (canvas.style) canvas.style.top = '9999px';
                Module.ckFriendContext = context;
            }
            // Opening and closing ordinary lobby panels should not trigger cloud reads.
            if (action !== 4 || !Module.ckRankInitialized) {
                context.postMessage({type: 'revenue', desktop: Module.ckDesktop, save: Module.ckRankSave, score: score, today: today, day: day, todayStolen: stolen});
                Module.ckRankInitialized = true;
            }
            if (action === 0) return 1;
            canvas = context.canvas;
            if (!Module.ckDesktop && !canvas.style) return 0;
            var info = wx.getWindowInfo ? wx.getWindowInfo() : wx.getSystemInfoSync();
            // Unity may render at a lower resolution than the device. Use window CSS pixels
            // for both placement and touch input, independently of the backing buffer.
            var w = width * info.windowWidth, h = height * info.windowHeight;
            var left = x * info.windowWidth, top = y * info.windowHeight;
            if (!(w > 0 && h > 0)) return 0;
            var shelf = action === 4;
            canvas.width = shelf ? 300 : Module.ckDesktop ? 600 : 1200;
            canvas.height = shelf ? 116 : Module.ckDesktop ? 780 : 1560;
            if (Module.ckDesktop) {
                context.postMessage({type: 'WXRender', shelf: shelf, medals: action === 3, x: left, y: top, width: w, height: h, devicePixelRatio: 1});
                return 2;
            }
            canvas.style.left = left + 'px';
            canvas.style.width = w + 'px';
            canvas.style.height = h + 'px';
            context.postMessage({type: 'WXRender', shelf: shelf, medals: action === 3, x: left, y: top, width: w, height: h, devicePixelRatio: 1});
            canvas.style.top = top + 'px';
            return 1;
        } catch (error) {
            console.warn('CKFriendBoard', action, error);
            return 0;
        }
    }
});
