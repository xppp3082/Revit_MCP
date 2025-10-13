using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Autodesk.Revit.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RevitMCPSDK.API.Models.JsonRPC;
using RevitMCPSDK.API.Interfaces;
using revit_mcp_plugin.Configuration;
using revit_mcp_plugin.Utils;
using System.Windows;

namespace revit_mcp_plugin.Core
{
    public class SocketService
    {
        private static SocketService _instance;
        private ClientWebSocket _webSocket;
        private Thread _connectionThread;
        private bool _isRunning;
        private bool _shouldReconnect;
        private string _serverUrl = DefaultSettings.MCP_SERVER_URL;
        private bool _autoReconnect = DefaultSettings.AUTO_RECONNECT;
        private int _reconnectInterval = DefaultSettings.RECONNECT_INTERVAL;
        private CancellationTokenSource _cancellationTokenSource;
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
        public bool IsConnected => _webSocket != null && _webSocket.State == WebSocketState.Open;

        public string ServerUrl
        {
            get => _serverUrl;
            set => _serverUrl = value;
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
                _serverUrl = configManager.Config.Settings.MCPServerUrl;
                _autoReconnect = configManager.Config.Settings.AutoReconnect;
                _reconnectInterval = configManager.Config.Settings.ReconnectInterval;
            }

            // Load commands
            CommandManager commandManager = new CommandManager(
                _commandRegistry, _logger, configManager, _uiApp);
            commandManager.LoadCommands();

            _logger.Info($"Socket service initialized. Target MCP Server: {_serverUrl}");
        }

        public void Start()
        {
            try
            {
                _isRunning = true;
                _shouldReconnect = true;
                _cancellationTokenSource = new CancellationTokenSource();

                _connectionThread = new Thread(ConnectToServerWrapper)
                {
                    IsBackground = true
                };
                _connectionThread.Start();

                _logger.Info($"Starting WebSocket connection to MCP Server at {_serverUrl}");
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

                // Cancel ongoing operations
                _cancellationTokenSource?.Cancel();

                // Close WebSocket connection
                if (_webSocket != null && _webSocket.State == WebSocketState.Open)
                {
                    try
                    {
                        _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Service stopped", CancellationToken.None).Wait(2000);
                    }
                    catch
                    {
                        // Ignore close errors
                    }
                }

                _webSocket?.Dispose();
                _webSocket = null;

                // Wait for threads to finish
                if (_connectionThread != null && _connectionThread.IsAlive)
                {
                    _connectionThread.Join(1000);
                }

                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;

                _logger.Info("WebSocket service stopped");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error stopping service: {ex.Message}");
            }
        }

        // Thread wrapper for async ConnectToServer method
        private void ConnectToServerWrapper()
        {
            try
            {
                ConnectToServerAsync().Wait();
            }
            catch (Exception ex)
            {
                _logger.Error($"Connection wrapper error: {ex.Message}");
            }
        }

        private async Task ConnectToServerAsync()
        {
            while (_isRunning && _shouldReconnect)
            {
                try
                {
                    _logger.Info($"Attempting to connect to MCP Server at {_serverUrl}...");

                    // Create new WebSocket instance
                    _webSocket = new ClientWebSocket();
                    
                    // Connect to WebSocket server
                    await _webSocket.ConnectAsync(new Uri(_serverUrl), _cancellationTokenSource.Token);

                    _logger.Info($"Successfully connected to MCP Server at {_serverUrl}");

                    // Start receiving messages
                    await ReceiveMessagesAsync();
                }
                catch (WebSocketException ex)
                {
                    _logger.Error($"WebSocket connection failed: {ex.Message}");
                }
                catch (Exception ex)
                {
                    _logger.Error($"Unexpected error: {ex.Message}");
                }
                finally
                {
                    // Clean up
                    if (_webSocket != null)
                    {
                        if (_webSocket.State == WebSocketState.Open)
                        {
                            try
                            {
                                await _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                            }
                            catch { }
                        }
                        _webSocket.Dispose();
                        _webSocket = null;
                    }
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

        private async Task ReceiveMessagesAsync()
        {
            byte[] buffer = new byte[8192];

            try
            {
                while (_isRunning && _webSocket.State == WebSocketState.Open)
                {
                    var segment = new ArraySegment<byte>(buffer);
                    WebSocketReceiveResult result;

                    try
                    {
                        result = await _webSocket.ReceiveAsync(segment, _cancellationTokenSource.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        _logger.Info("Receive operation cancelled");
                        break;
                    }
                    catch (WebSocketException ex)
                    {
                        _logger.Warning($"WebSocket error: {ex.Message}");
                        break;
                    }

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        _logger.Info("MCP Server closed the connection");
                        break;
                    }

                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        string message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                        _logger.Info($"Received message: {message}");

                        string response = ProcessJsonRPCRequest(message);

                        // Send response
                        try
                        {
                            byte[] responseData = Encoding.UTF8.GetBytes(response);
                            var responseSegment = new ArraySegment<byte>(responseData);
                            await _webSocket.SendAsync(responseSegment, WebSocketMessageType.Text, true, _cancellationTokenSource.Token);
                        }
                        catch (Exception ex)
                        {
                            _logger.Error($"Failed to send response: {ex.Message}");
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error in receive loop: {ex.Message}");
            }
        }

        private string ProcessJsonRPCRequest(string requestJson)
        {
            JsonRPCRequest request;

            try
            {
                // Parse JSON-RPC request
                request = JsonConvert.DeserializeObject<JsonRPCRequest>(requestJson);

                // Validate request format
                if (request == null || !request.IsValid())
                {
                    return CreateErrorResponse(
                        null,
                        JsonRPCErrorCodes.InvalidRequest,
                        "Invalid JSON-RPC request"
                    );
                }

                // Find command
                if (!_commandRegistry.TryGetCommand(request.Method, out var command))
                {
                    return CreateErrorResponse(request.Id, JsonRPCErrorCodes.MethodNotFound,
                        $"Method '{request.Method}' not found");
                }

                // Execute command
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
                // JSON parse error
                return CreateErrorResponse(
                    null,
                    JsonRPCErrorCodes.ParseError,
                    "Invalid JSON"
                );
            }
            catch (Exception ex)
            {
                // Other errors during request processing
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
