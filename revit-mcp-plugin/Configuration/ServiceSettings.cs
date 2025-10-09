using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace revit_mcp_plugin.Configuration
{
    /// <summary>
    /// Service settings class
    /// </summary>
    public class ServiceSettings
    {
        /// <summary>
        /// Log level
        /// </summary>
        [JsonProperty("logLevel")]
        public string LogLevel { get; set; } = DefaultSettings.LOG_LEVEL;

        /// <summary>
        /// MCP Server host address (e.g., "localhost" or "remote-server.com")
        /// </summary>
        [JsonProperty("mcpServerHost")]
        public string MCPServerHost { get; set; } = DefaultSettings.MCP_SERVER_HOST;

        /// <summary>
        /// MCP Server port
        /// </summary>
        [JsonProperty("port")]
        public int Port { get; set; } = DefaultSettings.PORT;

        /// <summary>
        /// Auto reconnect on connection lost
        /// </summary>
        [JsonProperty("autoReconnect")]
        public bool AutoReconnect { get; set; } = DefaultSettings.AUTO_RECONNECT;

        /// <summary>
        /// Reconnect interval in milliseconds
        /// </summary>
        [JsonProperty("reconnectInterval")]
        public int ReconnectInterval { get; set; } = DefaultSettings.RECONNECT_INTERVAL;
    }
}
