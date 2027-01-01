// WeChat owns the versioned subpackage cache. Release the transient JS copy
// immediately after copying into Unity and ignore stale callbacks after timeout.
mergeInto(LibraryManager.library, {
    CKPackPoll: function (name) {
        var group = UTF8ToString(name);
        var jobs = Module.ckPacks || (Module.ckPacks = Object.create(null));
        var job = jobs[group];
        if (!job) {
            job = jobs[group] = {started: Date.now()};
            function failed(error) {
                if (jobs[group] !== job) return;
                console.warn('CKPack', group, error);
                job.failed = true;
            }
            try {
                if (group === 'lobby') {
                    // Use the same URL and SDK cache as the startup preload.
                    var kit = GameGlobal.WXGameKit;
                    // The loader may already have consumed the in-memory queue.
                    var network = JSON.parse(wx.getFileSystemManager().readFileSync('wx-game-kit/config.json', 'utf-8')).network;
                    var path = network.preload.preloadList[0];
                    if (!/^StreamingAssets\/lobby-[0-9a-f]{32}\.bundle$/.test(path)) throw Error('Invalid lobby path');
                    var request = new kit.network.XMLHttpRequest();
                    job.request = request;
                    request.open('GET', network.dataFileCDN.replace(/\/$/, '') + '/' + path, true);
                    request.responseType = 'arraybuffer';
                    request.onerror = request.ontimeout = failed;
                    request.onload = function () {
                        if (jobs[group] !== job) return;
                        var raw = request.response;
                        if (request.status !== 200 || !raw || raw.byteLength < 8 || raw.byteLength > 16777216) {
                            failed('Lobby download failed');
                            return;
                        }
                        job.bytes = new Uint8Array(raw);
                    };
                    request.send();
                } else wx.loadSubpackage({
                    name: 'ck-' + group,
                    fail: failed,
                    success: function () {
                        if (jobs[group] !== job) return;
                        try {
                            wx.getFileSystemManager().readFile({
                                filePath: 'ck-' + group + '/assets.bin',
                                fail: failed,
                                success: function (result) {
                                    if (jobs[group] !== job) return;
                                    var raw = result.data;
                                    if (!raw || !raw.byteLength || raw.byteLength > 16777216) {
                                        failed('Invalid bundle size');
                                        return;
                                    }
                                    job.bytes = new Uint8Array(raw);
                                }
                            });
                        } catch (e) { failed(e); }
                    }
                });
            } catch (e) { failed(e); }
        }
        if (job.bytes) return job.bytes.length;
        if (job.failed || Date.now() - job.started > 30000) {
            delete jobs[group];
            if (!job.failed && job.request && job.request.abort) job.request.abort();
            return -1;
        }
        return 0;
    },
    CKPackRead: function (name, ptr, length) {
        var group = UTF8ToString(name);
        var job = Module.ckPacks[group];
        delete Module.ckPacks[group];
        if (!job || !job.bytes || job.bytes.length !== length || !ptr) return 0;
        HEAPU8.set(job.bytes, ptr);
        return 1;
    }
});
