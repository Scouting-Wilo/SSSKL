# Azure Monitor dashboard

The SSSKL dashboard is an Azure Monitor **workbook** on the API's Application Insights resource. It is defined in
`infra/monitoring/`:

| File | Contents |
|---|---|
| `ssskl-workbook.json` | The workbook itself (what the portal's **Edit → Advanced Editor** shows). |
| `main.bicep` | Deploys it as a shared workbook linked to an existing Application Insights resource. |

## What it shows

One time range picker (1 hour to 90 days) drives every section:

- **Overview tiles:** requests, failure rate, P95 response time, exceptions, order lines, revenue, topped-up amount and side-effect failures.
- **API health:** requests (succeeded/failed) and response time (P50/P95/P99) over time, failed requests by status code, exceptions by type, a table per endpoint, and the latest 5xx responses with their exception and `operation_Id`.
- **Kantine:** order lines, revenue and top-ups over time, revenue per product, and order lines by hour of the day in Dutch time.
- **Reliability:** side-effect failures, push deliveries per channel and outcome, background jobs, failing domain event handlers, rate limit hits, and a list of warnings (audit entries not saved, Turnstile, email, scheduled notifications, MediatR license).
- **Dependencies and runtime:** SQL, blob storage and outgoing HTTP calls, and the API's working set.

The queries are the ones in [APPLICATION_INSIGHTS_QUERIES.md](APPLICATION_INSIGHTS_QUERIES.md). Errors of the web app and
the mobile app are not in Application Insights; they are in Sentry (see `CLAUDE.md`).

## Before you deploy: telemetry has to reach Application Insights

The API only exports to Azure Monitor when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set
(`UseAzureMonitor()` in `Backend/SSSKL.ServiceDefaults/Extensions.cs`).

- **App Service (`sssklv2-app`):** **Settings → Environment variables** must have `APPLICATIONINSIGHTS_CONNECTION_STRING`
  with the connection string from the Application Insights resource's **Overview**. If you enabled Application Insights
  under **Monitoring → Application Insights** on the App Service, it is already there.
- **Docker:** set `APPLICATIONINSIGHTS_CONNECTION_STRING` in `.env`; both compose files pass it on.

Check that data arrives: Application Insights → **Logs**, run `requests | take 10`.

## Deploy

You need the Azure CLI, signed in with **Contributor** (or Workbook Contributor) on the resource group that holds
Application Insights.

```bash
az deployment group create \
  --resource-group <resource-group> \
  --template-file infra/monitoring/main.bicep \
  --parameters appInsightsName=<application-insights-name>
```

The workbook appears under **Application Insights → Workbooks** (and **Monitor → Workbooks**) as *SSSKL dashboard*.
Running the command again updates the same workbook. To put it on an Azure portal dashboard, open the workbook and use
**Pin** on a section or on the whole workbook.

Optional parameters: `workbookDisplayName` (default `SSSKL dashboard`) and `location` (default: the resource group's region).

## Changing it

Either edit `ssskl-workbook.json` and redeploy, or change the workbook in the portal and copy the JSON back from
**Edit → Advanced Editor** (the *Gallery Template* view) into `ssskl-workbook.json`. Keep `fallbackResourceIds` empty in
the file: `main.bicep` fills it in. Portal changes that aren't copied back are overwritten by the next deploy.

When you add a business metric to `SssklTelemetry` or a log message worth watching, add it to the workbook as well as to
`APPLICATION_INSIGHTS_QUERIES.md`.
