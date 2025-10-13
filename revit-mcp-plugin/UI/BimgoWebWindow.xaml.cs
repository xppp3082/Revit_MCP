using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace revit_mcp_plugin.UI
{
    /// <summary>
    /// Interaction logic for BimgoWebWindow.xaml
    /// </summary>
    public partial class BimgoWebWindow : Window
    {
        public BimgoWebWindow()
        {
            InitializeComponent();
            this.Loaded += WebViewWindow_Loaded;
        }

        private async void WebViewWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await webView.EnsureCoreWebView2Async(null);
            webView.Source = new Uri("https://dev.bimgo.ai/");
        }
    }
}
