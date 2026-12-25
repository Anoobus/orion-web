(() => {
    const advanced = document.getElementById('job-advanced-rates');
    if (!advanced) return;

    const singleRates = document.getElementById('job-single-rate');
    const yearlyRates = document.getElementById('job-yearly-rates');
    const forwardRate = document.getElementById('job-forward-rate');
    const rateSelects = yearlyRates.querySelectorAll('[data-yearly-rate]');
    const lastRate = rateSelects[rateSelects.length - 1];
    const rateError = document.getElementById('job-yearly-rate-error');
    const formSelect = window.M?.FormSelect;

    if (formSelect) {
        const selects = [...rateSelects, forwardRate];
        selects.forEach(select => select.classList.remove('browser-default'));

        // The site initializes Materialize selects on DOMContentLoaded.
        document.addEventListener('DOMContentLoaded', () => {
            selects.forEach(select => {
                const input = formSelect.getInstance(select)?.input;
                if (input) input.setAttribute('aria-labelledby', select.labels[0].id);
            });
        });

        yearlyRates.addEventListener('invalid', event => {
            const input = formSelect.getInstance(event.target)?.input;
            if (!input) return;

            event.preventDefault();
            if (event.target === yearlyRates.querySelector('[data-yearly-rate]:invalid')) {
                rateError.textContent = 'Select an hourly rate schedule for ' + event.target.labels[0].textContent + '.';
                rateError.hidden = false;
                input.focus();
            }
        }, true);
    }

    function showRateSettings() {
        singleRates.hidden = singleRates.disabled = advanced.checked;
        yearlyRates.hidden = yearlyRates.disabled = !advanced.checked;
    }

    advanced.addEventListener('change', showRateSettings);
    showRateSettings();

    rateSelects.forEach(select => {
        select.addEventListener('change', () => {
            rateError.hidden = true;
            const hint = select.closest('.job-year-rate').querySelector('[data-carried-rate]');
            if (hint) hint.hidden = select.value !== select.dataset.inheritedId;

            if (select === lastRate) {
                forwardRate.value = select.value;
                forwardRate.dispatchEvent(new Event('change'));
            }
        });
    });
})();
