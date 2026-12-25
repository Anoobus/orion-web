(() => {
    const rateForm = document.getElementById('hourly-rates-form');
    const save = document.getElementById('save-hourly-rates');
    const confirmation = document.getElementById('rate-confirmation');
    const inputs = Array.from(rateForm.querySelectorAll('input[data-employee-id]'));
    const saveError = document.getElementById('rate-save-error');
    const copyDialog = document.getElementById('copy-rate-dialog');
    let confirmedValues;
    let redirecting = false;
    const percentage = new Intl.NumberFormat('en-US', { style: 'percent', signDisplay: 'exceptZero', maximumFractionDigits: 2 });

    document.addEventListener('DOMContentLoaded', () => {
        document.querySelectorAll('.hourly-rate-select').forEach(select => {
            const trigger = select.parentElement.querySelector('input.select-dropdown');
            trigger?.setAttribute('aria-labelledby', select.labels[0].id);
        });

        if (copyDialog?.dataset.autoOpen === 'true') {
            copyDialog.showModal();
        }
    });

    function showError(element, message) {
        element.textContent = message;
        element.hidden = !message;
    }

    function formatRate(value) {
        const text = String(value);
        if (/^-?\d+$/.test(text)) {
            return text + '.00';
        }
        return /^-?\d*\.\d$/.test(text) ? text + '0' : text;
    }

    function updateTrend(input) {
        const previous = input.dataset.previousRate;
        const trend = document.getElementById(input.getAttribute('aria-describedby')).querySelector('[data-rate-change]');
        trend.textContent = previous && Number(previous) > 0 && input.value !== ''
            ? ' · ' + percentage.format((Number(input.value) - Number(previous)) / Number(previous))
            : '';
    }

    async function postForm(url, body) {
        const response = await fetch(url, { method: 'POST', headers: { Accept: 'application/json' }, body });
        if (!response.headers.get('Content-Type')?.includes('application/json')) {
            throw new Error('The request could not be completed. Reload the page and try again.');
        }
        const result = await response.json();
        if (!response.ok) {
            throw new Error(result.message);
        }
        return result;
    }

    async function saveRates(values) {
        save.disabled = true;
        try {
            const result = await postForm(rateForm.action, values);
            redirecting = true;
            window.location.assign(result.redirectUrl);
        } catch (exception) {
            showError(saveError, exception.message);
            save.disabled = false;
        }
    }

    inputs.forEach(input => {
        updateTrend(input);
        input.addEventListener('input', () => updateTrend(input));
        input.addEventListener('blur', () => {
            const formatted = formatRate(input.value);
            if (formatted !== input.value) {
                input.value = formatted;
            }
        });
    });

    const formerSection = document.getElementById('former-employee-section');
    const formerSaved = document.getElementById('former-employee-saved');
    const formerDeleted = document.getElementById('former-employee-deleted');
    const formerError = document.getElementById('former-employee-error');
    const historicalEmployee = document.getElementById('historical-employee');
    const historicalNormal = document.getElementById('historical-normal-rate');
    const historicalSom = document.getElementById('historical-som-rate');
    const addFormerEmployee = document.getElementById('add-former-employee');
    const originallySavedFormerIds = new Set(
        formerSaved ? [...formerSaved.querySelectorAll('.former-employee-row[data-saved="true"]')]
            .map(row => row.dataset.employeeId) : []);

    function formatFormerRateInput(input) {
        const formatted = formatRate(input.value);
        if (formatted !== input.value) {
            input.value = formatted;
        }
    }

    function bindFormerRateInput(input) {
        input.addEventListener('blur', () => formatFormerRateInput(input));
    }

    function isValidFormerRate(value) {
        if (!/^\d+(\.\d{1,4})?$/.test(value)) {
            return false;
        }
        const amount = Number(value);
        return amount >= 0 && amount <= 99999999.9999;
    }

    function formerRateValue(input) {
        formatFormerRateInput(input);
        return input.value.trim();
    }

    function refreshFormerEmployeeSelect() {
        const formSelect = window.M?.FormSelect;
        if (!formSelect || !historicalEmployee) {
            return;
        }
        formSelect.getInstance(historicalEmployee)?.destroy();
        formSelect.init(historicalEmployee, {});
        const trigger = historicalEmployee.parentElement.querySelector('input.select-dropdown');
        const label = document.getElementById('historical-employee-label');
        if (trigger && label) {
            trigger.setAttribute('aria-labelledby', label.id);
        }
    }

    function restoreFormerEmployeeOption(employeeId, name) {
        if ([...historicalEmployee.options].some(option => option.value === employeeId)) {
            return;
        }
        const option = document.createElement('option');
        option.value = employeeId;
        option.textContent = name;
        const later = [...historicalEmployee.options].slice(1)
            .find(existing => existing.textContent.localeCompare(name) > 0);
        historicalEmployee.insertBefore(option, later || null);
    }

    function setFormerEmployeeTombstones(employeeId, deleted) {
        formerDeleted.querySelectorAll(`[data-deleted-employee="${employeeId}"]`).forEach(input => input.remove());
        if (!deleted) {
            return;
        }
        [formerSaved.dataset.normalIndex, formerSaved.dataset.somIndex].forEach(index => {
            const input = document.createElement('input');
            input.type = 'hidden';
            input.name = `Schedules[${index}].Rates[${employeeId}]`;
            input.value = '';
            input.dataset.deletedEmployee = employeeId;
            formerDeleted.appendChild(input);
        });
    }

    function createFormerEmployeeRow(employeeId, name, normalRate, somRate, saved) {
        const row = document.createElement('div');
        row.className = 'former-employee-row';
        row.dataset.employeeId = employeeId;
        row.dataset.employeeName = name;
        row.dataset.saved = saved ? 'true' : 'false';

        const nameCell = document.createElement('div');
        nameCell.className = 'former-employee-name';
        nameCell.textContent = name;
        row.appendChild(nameCell);

        [['Normal', formerSaved.dataset.normalIndex, normalRate],
            ['SOM ISID', formerSaved.dataset.somIndex, somRate]].forEach(([label, index, value]) => {
            const field = document.createElement('div');
            field.className = 'former-employee-rate';
            const caption = document.createElement('span');
            caption.textContent = label;
            const input = document.createElement('input');
            input.type = 'number';
            input.min = '0';
            input.max = '99999999.9999';
            input.step = '0.0001';
            input.name = `Schedules[${index}].Rates[${employeeId}]`;
            input.value = value;
            input.dataset.formerRate = '';
            input.setAttribute('aria-label', `${name}, ${label}`);
            bindFormerRateInput(input);
            field.append(caption, input);
            row.appendChild(field);
        });

        const remove = document.createElement('button');
        remove.type = 'button';
        remove.className = 'btn grey darken-2 former-employee-delete';
        remove.textContent = 'Delete';
        remove.setAttribute('aria-label', `Delete ${name}`);
        row.appendChild(remove);
        return row;
    }

    function addFormerEmployeeRow() {
        const employeeId = historicalEmployee.value;
        const selected = historicalEmployee.selectedOptions[0];
        const name = selected?.textContent.trim() || '';
        const normalRate = formerRateValue(historicalNormal);
        const somRate = formerRateValue(historicalSom);
        if (!employeeId) {
            showError(formerError, 'Select a former employee to add.');
            return false;
        }
        if (normalRate === '' && somRate === '') {
            showError(formerError, 'Enter a Normal or SOM ISID rate for the former employee.');
            return false;
        }
        if ((normalRate !== '' && !isValidFormerRate(normalRate)) ||
            (somRate !== '' && !isValidFormerRate(somRate))) {
            showError(formerError, 'Enter valid nonnegative rates with up to four decimal places.');
            return false;
        }

        formerSaved.appendChild(createFormerEmployeeRow(
            employeeId, name, normalRate, somRate, originallySavedFormerIds.has(employeeId)));
        setFormerEmployeeTombstones(employeeId, false);
        selected.remove();
        historicalEmployee.value = '';
        historicalNormal.value = '';
        historicalSom.value = '';
        refreshFormerEmployeeSelect();
        showError(formerError, '');
        formerSection.open = true;
        return true;
    }

    function prepareFormerEmployeeSave() {
        if (!formerSaved) {
            return true;
        }

        const pendingEmployee = historicalEmployee.value !== '';
        const pendingRates = historicalNormal.value.trim() !== '' || historicalSom.value.trim() !== '';
        if (pendingEmployee || pendingRates) {
            if (!addFormerEmployeeRow()) {
                formerSection.open = true;
                return false;
            }
        }

        for (const row of formerSaved.querySelectorAll('.former-employee-row')) {
            const rates = [...row.querySelectorAll('input[data-former-rate]')].map(formerRateValue);
            if (rates.every(rate => rate === '')) {
                showError(formerError, `Enter a rate for ${row.dataset.employeeName} or delete that former employee.`);
                formerSection.open = true;
                return false;
            }
            if (rates.some(rate => rate !== '' && !isValidFormerRate(rate))) {
                showError(formerError, 'Enter valid nonnegative rates with up to four decimal places.');
                formerSection.open = true;
                return false;
            }
        }

        showError(formerError, '');
        return true;
    }

    if (formerSaved && historicalEmployee && historicalNormal && historicalSom && addFormerEmployee) {
        formerSaved.querySelectorAll('input[data-former-rate]').forEach(bindFormerRateInput);
        [historicalNormal, historicalSom].forEach(bindFormerRateInput);
        addFormerEmployee.addEventListener('click', addFormerEmployeeRow);
        formerSaved.addEventListener('click', event => {
            const button = event.target.closest('.former-employee-delete');
            if (!button) {
                return;
            }
            const row = button.closest('.former-employee-row');
            const employeeId = row.dataset.employeeId;
            restoreFormerEmployeeOption(employeeId, row.dataset.employeeName);
            setFormerEmployeeTombstones(employeeId, originallySavedFormerIds.has(employeeId));
            row.remove();
            historicalEmployee.value = '';
            refreshFormerEmployeeSelect();
            showError(formerError, '');
        });
    }

    rateForm.addEventListener('submit', async event => {
        event.preventDefault();
        if (save.disabled) return;

        showError(saveError, '');
        if (!prepareFormerEmployeeSave()) {
            return;
        }
        save.disabled = true;
        const values = new FormData(rateForm);
        try {
            const impact = await postForm(rateForm.dataset.previewUrl, values);
            if (new URLSearchParams(values).toString() !== new URLSearchParams(new FormData(rateForm)).toString()) {
                showError(saveError, 'Rates changed while checking job impact. Select Save again.');
                return;
            }

            if (!impact.hasChanges) {
                showError(saveError, 'No rate changes to save.');
                return;
            }

            const count = impact.affectedJobs;
            values.set('ConfirmedJobCount', count);
            if (count === 0) {
                await saveRates(values);
                return;
            }

            const jobs = count === 1 ? '1 job is' : count + ' jobs are';
            document.getElementById('rate-job-impact').textContent =
                jobs + ' assigned to the affected schedules. Their reports will use the new rates.';
            confirmedValues = values;
            confirmation.showModal();
        } catch (exception) {
            showError(saveError, exception.message);
        } finally {
            if (!confirmation.open && !redirecting) {
                save.disabled = false;
            }
        }
    });

    let savingConfirmedRates = false;
    confirmation.addEventListener('submit', async event => {
        event.preventDefault();
        const shouldSave = event.submitter?.value === 'save';
        if (shouldSave) {
            savingConfirmedRates = true;
        }
        confirmation.close();
        if (!shouldSave) {
            return;
        }

        try {
            await saveRates(confirmedValues);
        } finally {
            savingConfirmedRates = false;
        }
    });
    confirmation.addEventListener('close', () => {
        if (savingConfirmedRates || redirecting) {
            return;
        }
        save.disabled = false;
        save.focus();
    });

    const historyDialog = document.getElementById('rate-history-dialog');
    if (historyDialog) {
        const historyForm = document.getElementById('rate-history-form');
        const historyStart = document.getElementById('rate-history-start');
        const historyEnd = document.getElementById('rate-history-end');
        const historyError = document.getElementById('rate-history-error');
        const openHistory = document.getElementById('open-rate-history');
        openHistory.addEventListener('click', () => {
            showError(historyError, '');
            historyDialog.showModal();
        });
        document.getElementById('cancel-rate-history').addEventListener('click', () => historyDialog.close());
        historyDialog.addEventListener('close', () => openHistory.focus());
        historyForm.addEventListener('submit', event => {
            if (Number(historyStart.value) > Number(historyEnd.value)) {
                event.preventDefault();
                showError(historyError, 'Choose a starting year that is the same as or earlier than the ending year.');
            }
        });
    }

    if (!copyDialog) return;

    const openCopy = document.getElementById('open-copy-rates');
    const copyForm = document.getElementById('copy-rate-form');
    const copyButton = document.getElementById('copy-rate-button');
    const copyError = document.getElementById('rate-copy-error');
    openCopy.addEventListener('click', () => copyDialog.showModal());
    document.getElementById('skip-copy-rates').addEventListener('click', () => copyDialog.close());
    copyDialog.addEventListener('close', () => openCopy.focus());

    copyForm.addEventListener('submit', async event => {
        event.preventDefault();
        if (copyButton.disabled) return;

        showError(copyError, '');
        copyButton.disabled = true;
        try {
            const rates = await postForm(copyForm.action, new FormData(copyForm));
            if (!copyDialog.open) return;

            const amounts = new Map(rates.map(rate => [rate.kind + ':' + rate.employeeId, rate.rate]));
            inputs.forEach(input => {
                const amount = amounts.get(input.dataset.kind + ':' + input.dataset.employeeId);
                if (amount !== undefined) {
                    input.value = formatRate(amount);
                    updateTrend(input);
                }
            });
            copyDialog.close();
        } catch (exception) {
            showError(copyError, exception.message);
        } finally {
            copyButton.disabled = false;
        }
    });
})();
