# revit-mcp-plugin

[English](README.md) | 繁體中文

## 簡介

revit-mcp-plugin 是一個 Revit 插件，基於 MCP 協議製作，從而使 AI 可以對 Revit 進行互動。

本專案是 revit-mcp 專案中的一部分（接收訊息，裝載功能集，操作 Revit），還需要配合 [revit-mcp](https://github.com/revit-mcp/revit-mcp)（向 AI 提供 tools）以及 [revit-mcp-commandset](https://github.com/revit-mcp/revit-mcp-commandset)（具體的功能實作）使用。

## 環境需求

- Revit 2019~2024

## 使用方法

### 註冊插件

註冊插件，重啟 Revit

```
<?xml version="1.0" encoding="utf-8"?>
<RevitAddIns>
  <AddIn Type="Application">
    <Name>revit-mcp</Name>
    <Assembly>%your_path%\revit-mcp-plugin.dll</Assembly>
    <FullClassName>revit_mcp_plugin.Core.Application</FullClassName>
    <ClientId>090A4C8C-61DC-426D-87DF-E4BAE0F80EC1</ClientId>
    <VendorId>revit-mcp</VendorId>
    <VendorDescription>https://github.com/revit-mcp/revit-mcp-plugin</VendorDescription>
  </AddIn>
</RevitAddIns>
```

`%your_path%` 需要替換為實際編譯後的路徑

### 配置命令

附加模組 -> Revit MCP Plugin -> Settings

這個介面用於配置需要裝載到 Revit 中的命令，點擊 OpenCommandSetFolder 開啟存放命令集的資料夾，一個典型的命令集資料夾結構是這樣的

```
命令集名稱/
├── 2019/                                # 相容不同版本的執行檔
├── 2020/
├── 2021/
├── 2022/
├── 2023/
├── 2024/
└── command.json                                # 配置檔案
```

成功被識別的命令被勾選後，才會被載入和使用

### 啟用服務

附加模組 -> Revit MCP Plugin -> Revit MCP Switch

開啟服務，讓 AI 可以發現你的 Revit 程式，現在 AI 可以操控你的 Revit 了！

> 注意：如果啟用服務後，修改了配置的命令，可能需要重啟 Revit 才能使配置生效，這與是否命令已註冊相關

## 自訂命令

可以參考 [revit-mcp-commandset](https://github.com/revit-mcp/revit-mcp-commandset) 專案，開發自訂命令

## 專案檔案組織結構

```
revit-mcp-plugin/
├── Configuration/                            # 配置管理相關類
│   ├── CommandConfig.cs                      # 命令配置
│   ├── ConfigurationManager.cs               # 配置管理器
│   ├── DeveloperInfo.cs                      # 開發者資訊
│   ├── FrameworkConfig.cs                    # 框架配置
│   └── ServiceSettings.cs                    # 服務設定
│
├── Core/                                     # 程式入口和核心功能
│   ├── Application.cs                        # 應用程式入口點
│   ├── CommandExecutor.cs                    # 命令執行器
│   ├── CommandManager.cs                     # 命令管理器
│   ├── ExternalEventManager.cs               # 外部事件管理器
│   ├── MCPServiceConnection.cs               # MCP 服務連接
│   ├── RevitCommandRegistry.cs               # Revit 命令註冊
│   ├── Settings.cs                           # 應用程式設定
│   └── SocketService.cs                      # Socket 服務實作
│
├── Models/                                   # 資料模型
│   └── ...                                   # 各種資料模型類
│
├── UI/                                       # WPF 視窗介面
│   └── ...                                   # 介面相關類
│
└── Utils/                                    # 工具類
    ├── Logger.cs                             # 日誌工具
    └── PathManager.cs                        # 路徑管理工具
```

### Configuration 目錄

負責管理插件的各種配置資訊：

- CommandConfig.cs: 定義命令相關配置
- ConfigurationManager.cs: 管理配置的載入、儲存和存取
- DeveloperInfo.cs: 儲存開發者相關資訊
- FrameworkConfig.cs: 框架級別的配置設定
- ServiceSettings.cs: 服務相關設定

### Core 目錄

包含插件的核心功能和入口點：

- Application.cs: 應用程式入口點，負責初始化插件
- CommandExecutor.cs: 負責執行 Revit 命令的核心元件
- CommandManager.cs: 管理和調度插件中的各種命令
- ExternalEventManager.cs: 管理 Revit 外部事件
- MCPServiceConnection.cs: MCP 服務連接
- RevitCommandRegistry.cs: 註冊和管理可用的 Revit 命令
- Settings.cs: 觸發顯示設定介面
- SocketService.cs: 實作與外部客戶端的 Socket 通訊

### Models 目錄

包含資料模型類，用於在系統各部分之間傳遞資料。

### UI 目錄

包含插件的使用者介面相關元件，使用 WPF 框架實作。

### Utils 目錄

提供各種輔助工具：

- Logger.cs: 日誌記錄工具，用於除錯和錯誤追蹤
- PathManager.cs: 專案相關檔案路徑管理
