mergeInto(LibraryManager.library, {

    RequestBrowserFullscreen: function () {
        var elem = document.documentElement;
        if      (elem.requestFullscreen)       elem.requestFullscreen();
        else if (elem.webkitRequestFullscreen) elem.webkitRequestFullscreen();
        else if (elem.msRequestFullscreen)     elem.msRequestFullscreen();
    },

    InjectFullscreenButton: function () {
        // Remove any existing button first (safe to call multiple times)
        var existing = document.getElementById('uxf-fs-btn');
        if (existing) existing.remove();

        var btn = document.createElement('button');
        btn.id = 'uxf-fs-btn';
        btn.textContent = '⛶ Fullscreen';
        btn.style.cssText = [
            'position:fixed',
            'bottom:12px',
            'right:12px',
            'z-index:2147483647',
            'background:rgba(0,0,0,0.55)',
            'color:#fff',
            'border:1px solid rgba(255,255,255,0.4)',
            'padding:6px 14px',
            'font-size:13px',
            'font-family:sans-serif',
            'cursor:pointer',
            'border-radius:4px',
            'line-height:1.4'
        ].join(';');

        btn.addEventListener('mouseenter', function () {
            btn.style.background = 'rgba(0,0,0,0.85)';
        });
        btn.addEventListener('mouseleave', function () {
            btn.style.background = 'rgba(0,0,0,0.55)';
        });

        btn.addEventListener('click', function () {
            var elem = document.documentElement;
            if      (elem.requestFullscreen)       elem.requestFullscreen();
            else if (elem.webkitRequestFullscreen) elem.webkitRequestFullscreen();
            else if (elem.msRequestFullscreen)     elem.msRequestFullscreen();
        });

        // Hide while in fullscreen, reappear on exit
        function onFsChange() {
            var isFs = !!(document.fullscreenElement || document.webkitFullscreenElement);
            btn.style.display = isFs ? 'none' : 'block';
        }
        document.addEventListener('fullscreenchange',       onFsChange);
        document.addEventListener('webkitfullscreenchange', onFsChange);

        document.body.appendChild(btn);
    }

});
