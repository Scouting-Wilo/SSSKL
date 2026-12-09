// The SSSKL dashboard: an Azure Monitor workbook on the API's Application Insights resource.
// Deploy into the resource group that holds Application Insights (see docs/azure-monitor-dashboard.md):
//   az deployment group create -g <resource-group> -f infra/monitoring/main.bicep -p appInsightsName=<name>
// Redeploying updates the same workbook (its name is derived from the resource group and appInsightsName).

@description('Name of the existing Application Insights resource the API sends telemetry to.')
param appInsightsName string

@description('Title of the workbook in the portal.')
param workbookDisplayName string = 'SSSKL dashboard'

@description('Region of the workbook. Defaults to the resource group\'s region.')
param location string = resourceGroup().location

resource appInsights 'Microsoft.Insights/components@2020-02-02' existing = {
  name: appInsightsName
}

// ssskl-workbook.json is the workbook as the portal's Advanced Editor shows it; the queries run
// against appInsights, which is set as the workbook's fallback resource here.
var workbookContent = union(json(loadTextContent('ssskl-workbook.json')), {
  fallbackResourceIds: [
    toLower(appInsights.id)
  ]
})

resource workbook 'Microsoft.Insights/workbooks@2023-06-01' = {
  name: guid(resourceGroup().id, appInsightsName, 'ssskl-workbook')
  location: location
  kind: 'shared'
  properties: {
    displayName: workbookDisplayName
    category: 'workbook'
    sourceId: toLower(appInsights.id)
    version: 'Notebook/1.0'
    serializedData: string(workbookContent)
  }
}

output workbookId string = workbook.id
