# Job costing test plan

Use this checklist alongside the [one-pager](one-pager-design-doc.md). Run it on a disposable local SQL Server database or a staging copy. Use fictional rates, record the build and database used, and save example workbooks with the results. **UI** checks can be run by Zach or another admin. **Dev** checks need database, configuration, or request-level access.

## Test data and expected totals

Create or identify a test job with a multiplier of **3**, contingency of **10%**, and total budget of **$10,000**. Create a second job so you can verify that its hours and expenses are excluded. Use the same display name on the two active test employees if practical to verify that the report uses employee IDs.

| Employee | Normal | SOM ISID | Time on the test job within December 22–24, 2026 |
| --- | --- | --- | --- |
| Exempt admin | $50/hr | $60/hr | 4 regular hours and 2 overtime hours |
| Non-exempt standard user | $40/hr | $50/hr | 4 regular hours and 2 overtime hours |
| Disabled employee | Add $75/hr during the historical backfill test | Optional | Add 1 regular hour as a separate test variation |

Use **2026: Normal** initially. If testing in a later year, publish a schedule for the actual current year as well to check the Create Job default. Record **$100** under Time and Expense Expenditures for the standard user on **Monday, December 21**, and **$25** under Miscellaneous Expense for the same user on **Wednesday, December 23**. For the boundary test, add one regular hour for the exempt employee on Monday and a separate expense in the following week beginning December 26.

With the all-employee option checked, the base December 22–24 export has **$900** exempt labor, **$840** non-exempt labor, **$1,740** total labor, and **$125** expenses. **Grand Total is $1,865.** The Monday expense is included because it falls in the expense week of December 19–25. The Monday hour and following-week expense are outside this run.

## Hourly Rates and historical backfill

| ID | Run | Scenario | Expected result |
| --- | --- | --- | --- |
| RATE-01 | UI | Open **System Management → Hourly Rates** as an admin. Add several years and try the grid on a narrow window. | Each year has Normal and SOM ISID columns. The grid scrolls horizontally and employee names remain readable. Only active employees appear, with the built-in system account excluded. |
| RATE-02 | UI | Add the same year twice. Try a blank or invalid year. | Valid years create one draft per rate type. Duplicate or invalid requests show feedback and add no extra schedules. |
| RATE-03 | UI | Enter different amounts in both rate types. Save one draft, reload, then update and clear a rate in that draft. | Saved values persist under the correct year, type, and employee. Blank and zero have distinct meanings. Saving one column leaves the other column's stored values intact. |
| RATE-04 | UI, Dev | Submit a negative rate, more than four decimal places, or a value outside the field range. Test a valid four-decimal rate and zero. | Invalid inputs do not change stored rates. Valid values save without losing precision. A zero rate is present and a blank rate is missing. |
| RATE-05 | UI | Publish a draft with an active employee missing a rate. Then finish the column and publish again. | The first attempt saves the draft and explains what is required. After all active employees have rates, publication succeeds and the schedule appears on Create Job. |
| RATE-06 | UI | Draft a revision of a published schedule. Change one rate and publish the revision. Rerun a job that still uses the prior version, then switch that job to the revision and rerun. | The draft starts with copied rates. Publishing does not change existing job assignments or the prior version's rates. The revised rate affects the job after the admin reassigns it. |
| RATE-07 | UI, Dev | Open the same draft in two tabs. Save or publish in one tab, then submit the older copy from the other. | The stale submission gets a refresh message. The first change is preserved, and no duplicate versions or rates are created. |
| RATE-08 | UI | Use **Enter a rate for a former employee** to add $75 for the disabled test employee by email on a draft. Publish, assign it to the job, and include that employee's extra hour. | The former employee stays out of the main grid. The hour adds **$225** to Labor and Grand Total. An unknown or active email, an invalid rate, or a published schedule cannot be used with the historical form. |
| RATE-09 | UI | Give a test employee a rate, publish the schedule, and assign it to a job with their time. Disable that employee and rerun for the same dates. | The employee disappears from the rate grid. Their saved rate and historical labor still apply. No historical form entry is needed. |
| RATE-10 | Dev | In Development, enable the seed for the matching local test database. Set one rate by hand, use **Fill Missing Test Rates** twice, then disable the opt-in or point it at a nonmatching database. | The first seed fills blanks by rate type and exemption status. The second seed preserves the saved values. With the opt-in disabled, a nonmatching database, or a non-Development environment, the button is absent and the seed action is denied. |

## Create and Edit Job

| ID | Run | Scenario | Expected result |
| --- | --- | --- | --- |
| JOB-01 | UI | Open Create New Job with a published Normal schedule for the current year. Repeat without one while a prior-year or SOM ISID schedule is published. | The current-year Normal schedule is selected when available. Otherwise the admin chooses explicitly. Only published options appear. **Target Hours** has been replaced and defaults are **3**, **10%**, and blank budget. |
| JOB-02 | UI | Create a job using the defaults and a blank budget. Reload Edit Job. Change schedule, multiplier, contingency, and budget, save, and reopen. | All costing fields save and reload. The drop-down shows the assigned version. Leaving the budget blank works. Changing contingency or budget alone changes the header values while the labor calculation stays the same. |
| JOB-03 | UI, Dev | Attempt to create without a schedule, select an unpublished or unknown schedule in an integration test, or submit an invalid multiplier, contingency, or budget. | The server rejects the submission and retains enough form context to correct it. Check blank multiplier or contingency with a schedule, zero or negative multiplier, contingency outside 0–100%, negative budget, and unsupported input precision. |
| JOB-04 | UI, Dev | Open a legacy job with an existing Target Hours value and no costing settings. Save an ordinary job change, then backfill the costing settings. | The legacy job remains editable before backfill. Its saved Target Hours value survives both edits. The chosen costing settings appear after backfill. |
| JOB-05 | UI, Dev | Close a costed job and check the saved settings. Run the existing bulk-job update on a costed job and import a new job. | Close and bulk update preserve assigned costing values. The import still works and an imported job without costing can be backfilled later. Bulk-job responses omit the new costing fields. |

## Quick Job Time Report and Excel

| ID | Run | Scenario | Expected result |
| --- | --- | --- | --- |
| RPT-01 | UI | Run the base fixture for December 22–24 with all employees checked. Open the downloaded XLSX. | Labor **$1,740**, Grand Total **$1,865**. Both employees' hours are displayed. **Labor** immediately follows **Time and Expense Expenditures**. Header shows the budget, contingency, and multiplier as correctly formatted numeric cells. |
| RPT-02 | UI | Assign **2026: SOM ISID** and rerun the same fixture. Also run a separate date range spanning two calendar years with different published rates available. | The fixture gives **$2,130** Labor and **$2,255** Grand Total. When the date range spans years, all hours still use the job's assigned schedule. |
| RPT-03 | UI | Compare the base partial-week export with December 19–25. Include records on the first and last selected days and a different job in the same period. | Partial export shows expense weeks **December 19–25**. The whole-week run adds **$150** for the Monday hour for a **$2,015** Grand Total with the stated fixture. Both report endpoints are inclusive. Other-job and following-week records are excluded. |
| RPT-04 | UI | Run once with **Show All Employees For Job** checked and once cleared as the exempt admin in the fixture. | All-employee export shows the base fixture totals. The self export shows only the admin's included hours and expenses. With the stated fixture that is **$900** Labor and **$900** Grand Total. The workbook identifies the selected scope. |
| RPT-05 | UI | Start with the base fixture, then add two company vehicle days and 300 miles, a $400 Contractor/PO expense, and $20 of arc flash labels plus $2 postage. | Vehicle **$275**, Contractor/PO **$400**, Arc Flash **$22**, Time and Expense **$100**, and Miscellaneous **$25**. Labor stays **$1,740**. Grand Total is **$2,562**. Expense category amounts match the existing report rules. |
| RPT-06 | UI | Run a legacy job with no rate schedule. Then run a job with a published schedule that is missing a rate for one person with included time, such as an employee added after publication. | Labor and Grand Total show **Incomplete**. The workbook explains the missing job setup or identifies the employee with a missing rate. Existing expenses remain visible. A rate gap outside the report's dates or employee scope does not invalidate the result. |
| RPT-07 | UI | Run a configured job with hours only, expenses only, and neither. | Hours-only report shows Labor and Grand Total, with a zero Time and Expense row if needed. Expenses-only shows zero Labor and Grand Total equal to expenses. With no activity, both costs are zero. Headers, totals, and run information remain readable. |
| RPT-08 | UI, Dev | Give one employee hours on multiple tasks. Compare their labor to a hand calculation. Use two employees with the same display name and different rates, and include a rate or result with fractional cents. | Each task's hours appear once. Employees with the same name cost separately. Labor is summed in decimal and rounded to cents at the end. Excel hours formulas and totals match the displayed rows. |
| RPT-09 | UI, Dev | Submit missing dates, an end date before start, or an unknown job. Open a legacy workbook and each new workbook in Excel. | Invalid selections get a clear response and no bad workbook. Valid workbooks open without repair prompts. Labels, date ranges, formatted amounts, and report metadata stay legible with both short and long employee lists. |

## Permissions, migration, and release checks

| ID | Run | Scenario | Expected result |
| --- | --- | --- | --- |
| SEC-01 | UI, Dev | Sign in separately as an admin, standard employee, and supervisor. Try navigation and direct requests to the rate and job-costing actions. | Only admins can view or change the new rate and job settings. Standard employees and supervisors can still use the existing self-service report, with no budget, contingency, multiplier, Labor, or Grand Total in their workbooks. |
| SEC-02 | Dev | Exercise the report endpoint through the normal integration test client as a non-admin with the all-employee option set. Verify the rate and costing forms also require a valid anti-forgery token. | The all-employee request is denied. Missing or invalid form tokens are rejected and produce no stored changes. |
| MIG-01 | Dev | Apply the job costing migration to a staging copy of the pre-change database and restart the app. Check jobs, hours, expenses, users, and attachments against the copy's baseline. | The migration adds costing fields and tables without changing existing records. Legacy costing fields start blank and there are no seeded rates. The app starts normally on the migrated copy and after restart. |
| REG-01 | UI, Dev | Save and approve a timesheet, enter or edit an expense, use standard job assignment, and run a sample of the other existing Excel reports. Run the repository test suite. | Existing workflows still work. The previously recorded baseline was **12 passes and 2 failures** in the arc flash label and company vehicle expenditure tests. Compare any failures with the baseline and investigate changes. |
| REL-01 | UI | Rehearse Zach's setup in staging with one current job, one legacy job, and a historical employee. Compare the resulting workbooks to a hand calculation. | Zach can publish schedules and backfill the jobs independently. The calculations and access controls are confirmed before production rollout. |

Record each scenario ID as **Pass**, **Fail**, or **Blocked**, with the test data or workbook used and any follow-up. The implementation checks recorded in the one-pager can supply prior evidence. Mark a checklist item passed when its expected outcome has been confirmed for the release build.
