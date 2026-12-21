window.calendarSettings = {
    load: function() {
        return localStorage.getItem('yats.weekViewSettings');
    },
    save: function(json) {
        localStorage.setItem('yats.weekViewSettings', json);
    }
};

// Moves the weekly progress bar element to sit directly above the scheduler's weekday header
// row (.rz-slot-header cells are confirmed to live inside a wrapping ".rz-view-header"
// container). Using insertBefore (rather than absolute positioning + measured heights) means
// no pixel/height math is needed and the bar can never overlap other content, since it becomes
// a normal sibling in document flow. Called after every render, since Radzen may rebuild this
// part of the DOM on reload.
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

            // Fallback: .rz-view-header not found (e.g. a different Radzen view structure) -
            // keep the bar as the first element inside the wrapper, directly above the whole
            // scheduler (i.e. between the page title above and the scheduler's own arrows/title row)
            if (wrapperElement.firstElementChild !== progressBarElement) {
                wrapperElement.insertBefore(progressBarElement, wrapperElement.firstElementChild);
            }
        });
    }
};
