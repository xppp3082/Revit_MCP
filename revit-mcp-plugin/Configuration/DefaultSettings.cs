using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace revit_mcp_plugin.Configuration
{
    /// <summary>
    /// Centralized default settings constants
    /// </summary>
    public static class DefaultSettings
    {
        /// <summary>
        /// Default MCP Server host address
        /// </summary>
        public const string MCP_SERVER_HOST = "localhost";

        /// <summary>
        /// Default MCP Server port
        /// </summary>
        public const int PORT = 8080;

        /// <summary>
        /// Default log level
        /// </summary>
        public const string LOG_LEVEL = "Info";

        /// <summary>
        /// Default auto reconnect setting
        /// </summary>
        public const bool AUTO_RECONNECT = true;

        /// <summary>
        /// Default reconnect interval in milliseconds
        /// </summary>
        public const int RECONNECT_INTERVAL = 5000;
    }
}

