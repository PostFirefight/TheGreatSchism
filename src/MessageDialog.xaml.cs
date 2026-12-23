using System.Windows;
using System.Windows.Input;

namespace TheGreatSchism
{
    enum DialogChoice { None, Main, Other }

    /// <summary>A question with two answers. Escape picks neither.</summary>
    public partial class MessageDialog : Window
    {
        DialogChoice choice = DialogChoice.None;

        MessageDialog()
        {
            InitializeComponent();
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        }

        internal static DialogChoice Ask(Window owner, string heading, string body, string main, string other)
        {
            var d = new MessageDialog { Title = heading };
            if (owner.IsVisible && owner.WindowState != WindowState.Minimized) d.Owner = owner;
            else
            {
                d.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                d.Topmost = true;
            }
            d.Heading.Text = heading;
            d.Body.Text = body;
            d.MainButton.Content = main;
            d.OtherButton.Content = other;
            d.Loaded += delegate { d.MainButton.Focus(); };
            d.ShowDialog();
            return d.choice;
        }

        void OnMain(object sender, RoutedEventArgs e) { choice = DialogChoice.Main; Close(); }
        void OnOther(object sender, RoutedEventArgs e) { choice = DialogChoice.Other; Close(); }
    }
}
