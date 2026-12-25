document.addEventListener('DOMContentLoaded', () => {
    if (!window.M?.Autocomplete) {
        return;
    }

    for (const picker of document.querySelectorAll('[data-report-job-picker]')) {
        const selectField = picker.querySelector('[data-job-select]');
        const searchField = picker.querySelector('[data-job-search]');
        const select = selectField.querySelector('select');
        const search = searchField.querySelector('input');
        const jobs = Array.from(select.options).filter(option => option.value);
        const jobIdsByLabel = new Map(jobs.map(option => [option.text.toLowerCase(), option.value]));

        function updateSelection() {
            const label = search.value.trim().toLowerCase();
            select.value = jobIdsByLabel.get(label) ?? '';
            search.setCustomValidity(label && !select.value ? 'Choose a job from the suggestions.' : '');
        }

        M.Autocomplete.init(search, {
            data: Object.fromEntries(jobs.map(option => [option.text, null])),
            limit: 15,
            onAutocomplete: updateSelection
        });
        search.value = select.value ? select.selectedOptions[0].text : '';
        search.addEventListener('input', updateSelection);
        select.form.addEventListener('submit', event => {
            updateSelection();
            if (!search.reportValidity()) {
                event.preventDefault();
            }
        });

        select.required = false;
        search.required = true;
        selectField.hidden = true;
        searchField.hidden = false;
    }
});
