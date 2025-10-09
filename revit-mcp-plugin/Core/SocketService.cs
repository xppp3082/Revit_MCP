using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Autodesk.Revit.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RevitMCPSDK.API.Models.JsonRPC;
using RevitMCPSDK.API.Interfaces;
using revit_mcp_plugin.Configuration;
using revit_mcp_plugin.Utils;

namespace revit_mcp_plugin.Core
{
    public class SocketService
    {
        private static SocketService _instance;
        private TcpClient _client;
        private Thread _connectionThread;
        private Thread _receiveThread;
        private bool _isRunning;
        private bool _shouldReconnect;
        private string _serverHost = DefaultSettings.MCP_SERVER_HOST;
        private int _port = DefaultSettings.PORT;
        private bool _autoReconnect = DefaultSettings.AUTO_RECONNECT;
        private int _reconnectInterval = DefaultSettings.RECONNECT_INTERVAL;
        private UIApplication _uiApp;
        private ICommandRegistry _commandRegistry;
        private ILogger _logger;
        private CommandExecutor _commandExecutor;

        public static SocketService Instance
        {
            get
            {
                if(_instance == null)
                    _instance = new SocketService();
                return _instance;
            }
        }

        private SocketService()
        {
            _commandRegistry = new RevitCommandRegistry();
            _logger = new Logger();
        }

        public bool IsRunning => _isRunning;
        public bool IsConnected => _client != null && _client.Connected;

        public int Port
        {
            get => _port;
            set => _port = value;
        }

        public string ServerHost
        {
            get => _serverHost;
            set => _serverHost = value;
        }

        // Initialize service
        public void Initialize(UIApplication uiApp)
        {
            _uiApp = uiApp;

            // Initialize event manager
            ExternalEventManager.Instance.Initialize(uiApp, _logger);

            // Log current Revit version
            var versionAdapter = new RevitMCPSDK.API.Utils.RevitVersionAdapter(_uiApp.Application);
            string currentVersion = versionAdapter.GetRevitVersion();
            _logger.Info("Current Revit version: {0}", currentVersion);

            // Create command executor
            _commandExecutor = new CommandExecutor(_commandRegistry, _logger);

            // Load configuration and register commands
            ConfigurationManager configManager = new ConfigurationManager(_logger);
            configManager.LoadConfiguration();
            
            // Read MCP Server settings from configuration
            if (configManager.Config?.Settings != null)
            {
                _serverHost = configManager.Config.Settings.MCPServerHost;
                _port = configManager.Config.Settings.Port;
                _autoReconnect = configManager.Config.Settings.AutoReconnect;
                _reconnectInterval = configManager.Config.Settings.ReconnectInterval;
            }

            // Load commands
            CommandManager commandManager = new CommandManager(
                _commandRegistry, _logger, configManager, _uiApp);
            commandManager.LoadCommands();

            _logger.Info($"Socket service initialized. Target MCP Server: {_serverHost}:{_port}");
        }

        public void Start()
        {
            if (_isRunning) return;

            try
            {
                _isRunning = true;
                _shouldReconnect = true;

                _connectionThread = new Thread(ConnectToServer)
                {
                    IsBackground = true
                };
                _connectionThread.Start();

                _logger.Info($"Starting connection to MCP Server at {_serverHost}:{_port}");
            }
            catch (Exception ex)
            {
                _isRunning = false;
                _logger.Error($"Failed to start service: {ex.Message}");
            }
        }

        public void Stop()
        {
            if (!_isRunning) return;

            try
            {
                _isRunning = false;
                _shouldReconnect = false;

                // Close connection
                _client?.Close();
                _client = null;

                // Wait for threads to finish
                if (_receiveThread != null && _receiveThread.IsAlive)
                {
                    _receiveThread.Join(1000);
                }

                if (_connectionThread != null && _connectionThread.IsAlive)
                {
                    _connectionThread.Join(1000);
                }

                _logger.Info("Socket service stopped");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error stopping service: {ex.Message}");
            }
        }

        private void ConnectToServer()
        {
            while (_isRunning && _shouldReconnect)
            {
                try
                {
                    _logger.Info($"Attempting to connect to MCP Server at {_serverHost}:{_port}...");
                    
                    _client = new TcpClient();
                    _client.Connect(_serverHost, _port);

                    _logger.Info($"Successfully connected to MCP Server at {_serverHost}:{_port}");

                    // Start receiving thread
                    _receiveThread = new Thread(ReceiveMessages)
                    {
                        IsBackground = true
                    };
                    _receiveThread.Start();

                    // Wait for receive thread to finish (connection lost)
                    _receiveThread.Join();
                }
                catch (SocketException ex)
                {
                    _logger.Error($"Connection failed: {ex.Message}");
                }
                catch (Exception ex)
                {
                    _logger.Error($"Unexpected error: {ex.Message}");
                }

                // Clean up
                if (_client != null)
                {
                    _client.Close();
                    _client = null;
                }

                // Reconnect if needed
                if (_isRunning && _shouldReconnect && _autoReconnect)
                {
                    _logger.Info($"Reconnecting in {_reconnectInterval / 1000} seconds...");
                    Thread.Sleep(_reconnectInterval);
                }
                else
                {
                    break;
                }
            }
        }

        private void ReceiveMessages()
        {
            if (_client == null || !_client.Connected)
                return;

            NetworkStream stream = null;
            try
            {
                stream = _client.GetStream();
                byte[] buffer = new byte[8192];

                while (_isRunning && _client.Connected)
                {
                    int bytesRead = 0;

                    try
                    {
                        bytesRead = stream.Read(buffer, 0, buffer.Length);
                    }
                    catch (IOException)
                    {
                        // Connection lost
                        _logger.Warning("Connection to MCP Server lost");
                        break;
                    }

                    if (bytesRead == 0)
                    {
                        // Server closed connection
                        _logger.Info("MCP Server closed the connection");
                        break;
                    }

                    string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    _logger.Info($"Received message: {message}");

                    string response = ProcessJsonRPCRequest(message);

                    // Send response
                    try
                    {
                        byte[] responseData = Encoding.UTF8.GetBytes(response);
                        stream.Write(responseData, 0, responseData.Length);
                        stream.Flush();
                    }
                    catch (IOException ex)
                    {
                        _logger.Error($"Failed to send response: {ex.Message}");
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error in receive loop: {ex.Message}");
            }
            finally
            {
                stream?.Close();
            }
        }

        private string ProcessJsonRPCRequest(string requestJson)
        {
            JsonRPCRequest request;

            try
            {
                // 解析JSON-RPC请求
                request = JsonConvert.DeserializeObject<JsonRPCRequest>(requestJson);

                // 验证请求格式是否有效
                if (request == null || !request.IsValid())
                {
                    return CreateErrorResponse(
                        null,
                        JsonRPCErrorCodes.InvalidRequest,
                        "Invalid JSON-RPC request"
                    );
                }

                // 查找命令
                if (!_commandRegistry.TryGetCommand(request.Method, out var command))
                {
                    return CreateErrorResponse(request.Id, JsonRPCErrorCodes.MethodNotFound,
                        $"Method '{request.Method}' not found");
                }

                // 执行命令
                try
                {                
                    object result = command.Execute(request.GetParamsObject(), request.Id);

                    return CreateSuccessResponse(request.Id, result);
                }
                catch (Exception ex)
                {
                    return CreateErrorResponse(request.Id, JsonRPCErrorCodes.InternalError, ex.Message);
                }
            }
            catch (JsonException)
            {
                // JSON解析错误
                return CreateErrorResponse(
                    null,
                    JsonRPCErrorCodes.ParseError,
                    "Invalid JSON"
                );
            }
            catch (Exception ex)
            {
                // 处理请求时的其他错误
                return CreateErrorResponse(
                    null,
                    JsonRPCErrorCodes.InternalError,
                    $"Internal error: {ex.Message}"
                );
            }
        }

        private string CreateSuccessResponse(string id, object result)
        {
            var response = new JsonRPCSuccessResponse
            {
                Id = id,
                Result = result is JToken jToken ? jToken : JToken.FromObject(result)
            };

            return response.ToJson();
        }

        private string CreateErrorResponse(string id, int code, string message, object data = null)
        {
            var response = new JsonRPCErrorResponse
            {
                Id = id,
                Error = new JsonRPCError
                {
                    Code = code,
                    Message = message,
                    Data = data != null ? JToken.FromObject(data) : null
                }
            };

            return response.ToJson();
        }
    }
}
