using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using revit_mcp_plugin.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace revit_mcp_plugin.Core
{
    [Transaction(TransactionMode.Manual)]
    public class BimgoAgentChat:IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message,ElementSet elements)
        {
            var window = new BimgoWebWindow();
            window.ShowDialog(); // or using show() for multiThread
            return Result.Succeeded;
        }
    }
}
