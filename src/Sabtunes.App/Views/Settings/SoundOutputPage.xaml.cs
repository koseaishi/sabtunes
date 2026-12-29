using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.ViewModels.Settings;

namespace Sabtunes.App.Views.Settings;

/// <summary>
/// Where the sound goes, and what may change it on the way.
/// </summary>
public partial class SoundOutputPage : UserControl
{
    public SoundOutputPage()
    {
        InitializeComponent();
    }

    private SoundOutputViewModel? ViewModel => DataContext as SoundOutputViewModel;

    private void OnLoaded(object sender, RoutedEventArgs e) => ViewModel?.RefreshCommand.Execute(null);

    private void OnWayPicked(object sender, SelectionChangedEventArgs e) => ViewModel?.PickWayCommand.Execute(WayBox.SelectedItem);

    private void OnDevicePicked(object sender, SelectionChangedEventArgs e) => ViewModel?.PickDeviceCommand.Execute(DeviceBox.SelectedItem);

    private void OnChannelsPicked(object sender, SelectionChangedEventArgs e) => ViewModel?.PickChannelsCommand.Execute(ChannelBox.SelectedItem);

    private void OnGainPicked(object sender, SelectionChangedEventArgs e) => ViewModel?.PickGainCommand.Execute(GainBox.SelectedItem);
}
