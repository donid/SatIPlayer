window.satIpScheduler = {
    // Scrolls the first element matching the selector to the vertical centre of its scroll container.
    // Returns false if the element does not exist (yet).
    scrollIntoView: function (selector) {
        const element = document.querySelector(selector);
        if (!element) {
            return false;
        }

        element.scrollIntoView({ block: "center", inline: "nearest", behavior: "instant" });
        return true;
    },

    // Opens the suggestion list of a RadzenAutoComplete with OpenOnFocus: re-focusing the input
    // triggers Radzen's own focus handler, which opens the popup.
    openAutoComplete: function (inputSelector) {
        const input = document.querySelector(inputSelector);
        if (!input) {
            return;
        }

        input.blur();
        input.focus();
    },

    // Spin-edit behaviour: the mouse wheel steps the value of the field that has the focus.
    // Each wrapper carries data-step-field="start|end|duration|marginStart|marginEnd"; wrappers with
    // data-step-keys (Start/End) also step with arrow up/down. The numeric fields keep their own arrow keys.
    attachTimeSteppers: function (dotNetRef) {
        document.querySelectorAll("[data-step-field]").forEach(wrapper => {
            if (wrapper._satIpStepAttached) {
                return;
            }

            wrapper._satIpStepAttached = true;
            const field = wrapper.dataset.stepField;
            const step = (e, steps) => {
                // Capture phase + stopPropagation keeps the date picker from handling the key itself.
                e.preventDefault();
                e.stopPropagation();
                dotNetRef.invokeMethodAsync("StepTime", field, steps);
            };

            wrapper.addEventListener("keydown", e => {
                if (!wrapper.hasAttribute("data-step-keys") || e.target.tagName !== "INPUT" || e.altKey || e.ctrlKey || e.metaKey) {
                    return;
                }

                if (e.key === "ArrowUp") {
                    step(e, 1);
                } else if (e.key === "ArrowDown") {
                    step(e, -1);
                }
            }, true);

            wrapper.addEventListener("wheel", e => {
                const input = wrapper.querySelector("input");
                if (!input || document.activeElement !== input || e.deltaY === 0) {
                    return;
                }

                step(e, e.deltaY < 0 ? 1 : -1);
            }, { capture: true, passive: false });
        });
    }
};
