using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using System;

namespace revit_mcp_plugin.Core
{
    [Transaction(TransactionMode.Manual)]
    public class MCPServiceConnection : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                // Get socket service
                SocketService service = SocketService.Instance;

                if (service.IsRunning)
                {
                    service.Stop();
                    TaskDialog.Show("Revit MCP", 
                        "Disconnected from MCP Server\n\n" +
                        "The connection to MCP Server has been closed.");
                }
                else
                {
                    service.Initialize(commandData.Application);
                    service.Start();
                    
                    string dialogMessage = $"Connecting to MCP Server...\n\n" +
                                          $"Host: {service.ServerHost}\n" +
                                          $"Port: {service.Port}\n\n" +
                                          $"Connection status: {(service.IsConnected ? "Connected" : "Connecting...")}";
                    
                    TaskDialog.Show("Revit MCP", dialogMessage);
                }

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }
    }
}
