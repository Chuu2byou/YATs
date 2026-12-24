window.calendarSettings = {
    load: function() {
        return localStorage.getItem('yats.weekViewSettings');
    },
    save: function(json) {
        localStorage.setItem('yats.weekViewSettings', json);
    }
};

// Moves the weekly progress bar directly above the weekday header row (.rz-view-header)
window.calendarLayout = {
    position: function (wrapperElement, progressBarElement) {
        requestAnimationFrame(() => {
            if (!wrapperElement || !progressBarElement) {
                return;
            }

            const viewHeader = wrapperElement.querySelector('.rz-view-header');
            if (viewHeader && viewHeader.parentElement) {
                if (progressBarElement.nextElementSibling !== viewHeader) {
                    viewHeader.parentElement.insertBefore(progressBarElement, viewHeader);
                }
                return;
            }

            // Fallback: .rz-view-header not found - place bar above the whole scheduler
            if (wrapperElement.firstElementChild !== progressBarElement) {
                wrapperElement.insertBefore(progressBarElement, wrapperElement.firstElementChild);
            }
        });
    }
};
