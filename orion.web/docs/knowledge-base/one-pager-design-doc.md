# Timesheet site job costing

**Status** — Implemented in the repo on December 24, 2026. Deployment and real rate backfill are pending. Based on Zach McIntyre’s August 5, 2026 “Timesheet Site” email.

## Goal

Show the cost of a job for the selected Quick Job Time Report period. Keep the existing expense breakdown, calculate labor from recorded hours and the job’s selected rate schedule, and show a grand total alongside the job’s budget settings.

## Agreed behavior

| Area | Change |
| --- | --- |
| Hourly Rates | Add an admin page under **System Management**. The grid lists active employees and excludes the built-in `admin@company.com` account, which the report already excludes. The **Year** selector defaults to the current year and lists years from 2020 through two years beyond the current year. The grid shows the prior year’s rate and percentage change for each employee and schedule. For a year with no rates, an admin can copy active employees’ rates from another year with a signed percentage adjustment. **Save** shows how many assigned jobs use the changed rates, then applies the confirmed edits for both schedules together. **Cancel** reloads its saved rates. Switching to an existing year loads its saved rates. Retain saved rates for employees who later become Disabled. For historical backfill, enter a disabled employee’s rate by email on either schedule. |
| Job setup | Replace **Target Hours** on Create New Job with **Hourly Rates**, listing ready schedules such as **2026: Normal**. Default to the current year’s Normal schedule when ready. Otherwise require a selection. Admins can use one schedule for all years or choose **Advanced settings** on Create or Edit Job. Advanced settings requires a schedule for each year with positive booked hours. If the job has no hours yet, select a schedule for the current year. The latest selection carries forward as the default for later years. Add **Multiplier** (default 3), **Contingency** (default 10%), and **Total Budget** (blank). Show and edit all four settings on the existing Edit Job page. Preserve stored Target Hours values through the migration. |
| Labor and total | Use the single schedule or, in Advanced settings, the schedule selected for each time entry’s work year. Carry the latest selection forward into years without a later choice. For exempt employees, multiply the rate and job multiplier by regular plus overtime hours. For non-exempt employees, multiply the rate and job multiplier by regular hours plus 1.5 times overtime hours. Put **Labor** directly below **Time and Expense Expenditures** and show **Grand Total** as expenses plus labor. Display **Total Budget**, **Contingency**, and **Multiplier** in the header. Contingency is a planning figure and stays outside the total. |
| Report period | Labor uses the same dated time entries and employee scope as the hours shown. Expenses keep the existing inclusive `WeekId` filter for the same job and employee scope. The app maps each selected date to its Saturday–Friday week. A Tuesday–Thursday run counts three days of labor and the entire week’s expenses, so show the expense week range when it extends beyond the selected dates. This preserves historical expense reporting. |
| Access and rollout | Admins can manage rates and job costing settings and see costing fields in the export. Enforce these permissions and the existing admin-only all-employee report option on the server. Other employees keep their existing self-service report. Provide opt-in, fictional dev rates for both schedule types and both exemption cases in a local test database. Production starts with empty schedules. Zach will enter real rates and assign schedules to existing jobs by hand. |

## Implementation handoff

1. Add an additive EF Core migration for rate schedules and employee rates, with unique keys for year and type and for schedule and employee. Add nullable costing settings for legacy jobs. Use decimal values for money and the multiplier. Reuse the Job DTOs, repository, and Razor forms. Validate schedule readiness and submitted values on the server.
2. Keep existing single schedules and migrate jobs with previously configured year changes into Advanced settings. Rate edits take effect for jobs using the schedule after an admin confirms the count of affected jobs. For jobs linked to older revisions, apply the edited employee rates to those schedules as well. The employee model currently stores a single exemption flag. Exact reproduction after later rate edits, exemption changes, or other job-setting changes would require additional history and remains an open requirement.
3. Extend the Quick Job Time Report query to carry employee IDs and exemption status, and calculate labor server-side before writing the Excel workbook. If a schedule or contributing employee rate is missing, identify the gap and leave Labor and Grand Total incomplete. Verify the export against a hand calculation and cover both exemption cases, partial weeks, disabled employees, missing rates, and direct report requests by non-admins.

## Rollout

- In Development with SQL Server on the local machine, set `HourlyRates:DevelopmentSeedDatabase` to the name of the disposable database in `ConnectionStrings:SiteConnection`. As an admin, choose a year, select **Fill Missing Test Rates on Save**, and click **Save**. This fills missing rates for the selected year.
- In production, Zach can select a year, fill and save the schedules, then use Edit Job to backfill settings. A schedule becomes available for new jobs once every active employee has a rate.
- The additive migration and admin and employee workflows were verified on disposable local SQL Server data, including the workbook totals, partial-week dates, and a legacy job backfill. The scratch database needed a fixture-only rename from `EmployeeJob` to `EmployeeJobs` because the earlier migrations and model use different names. The existing suite had 12 passes and two expense test failures, both reproduced against the original app.

### Former employee backfill example

In the local database reviewed on December 24, 2026, Brian Wahtola was marked **Disabled** and had logged **1 regular hour** on job **0424-0400** on **October 22, 2026**. The job had no assigned rate schedule.

1. In **System Management → Hourly Rates**, select **2026**.
2. Under **Enter a rate for a former employee**, select **Normal**, enter Brian’s employee email and actual hourly rate, and click **Save**. Review the affected job count and confirm. Brian stays Disabled and remains outside the main grid.
3. On **Edit Job**, assign the saved schedule to **0424-0400**. Run the Quick Job Time Report as an admin with **Show All Employees For Job** checked and a date range that includes October 22. At a fictional **$50/hour** and a multiplier of **3**, that entry contributes **$150** to Labor.

If Brian already has a saved rate on the schedule assigned to a job, the report uses it automatically. This form is for historical rates that are missing or need correction.

Hosting is a separate decision pending approval. If the site moves, rehearse restoring both SQL Server databases and uploaded files, verify core workflows, and agree on downtime and rollback before cutover.
