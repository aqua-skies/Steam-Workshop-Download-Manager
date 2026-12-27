using System.Windows;
using System.Windows.Controls;
using Swdm2.App.Boot;

namespace Swdm2.App.Ui.Controls;

public partial class PriceChannelSettings : UserControl
{
    public static Uri RegistrationUrl { get; } = new("https://isthereanydeal.com/apps/my/");
    private void RegisterItad_Click(object sender, RoutedEventArgs e)
    {
        Swdm2.App.Ui.Pages.PriceSectionPage.OpenLink(RegistrationUrl);
    }
    private bool _loaded;
    private bool _useLegacy = true;
    public PriceChannelSettings() => InitializeComponent();

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            var loaded = await PriceServices.LoadSettingsAsync();
            _useLegacy = loaded.Settings.UseLegacyItadKey;
            BaseUrl.Text = loaded.Settings.BaseUrl ?? string.Empty;
            ModelId.Text = loaded.Settings.ModelId ?? string.Empty;
            Country.Text = loaded.Settings.Country;
            Currency.Text = loaded.Settings.Currency;
            UpdateStatus(loaded.ItadConfigured, loaded.LlmKeyConfigured);
        }
        catch
        {
            ChannelStatus.Text = "价格渠道配置暂时无法读取，请检查配置与本机凭据。";
            _loaded = false;
        }
    }

    private void UpdateStatus(bool itad, bool llmKey)
    {
        var llm = llmKey && !string.IsNullOrWhiteSpace(BaseUrl.Text) && !string.IsNullOrWhiteSpace(ModelId.Text);
        ChannelStatus.Text = $"ITAD：{(itad ? "已配置" : "未配置·不可用")}；AI：{(llm ? "已配置·报价待核验" : "未配置·不可用")}";
    }

    private async void OnSave(object sender, RoutedEventArgs e)
    {
        SaveButton.IsEnabled = false;
        try
        {
            await PriceServices.SaveSettingsAsync(new Swdm2.App.Boot.PriceChannelSettings
            {
                BaseUrl = BaseUrl.Text.Trim(), ModelId = ModelId.Text.Trim(), UseLegacyItadKey = _useLegacy,
                Country = Country.Text.Trim(), Currency = Currency.Text.Trim(),
            }, ItadKey.Password, LlmKey.Password, ClearItad.IsChecked == true, ClearLlm.IsChecked == true);
            ItadKey.Clear();
            LlmKey.Clear();
            ClearItad.IsChecked = ClearLlm.IsChecked = false;
            var loaded = await PriceServices.LoadSettingsAsync();
            _useLegacy = loaded.Settings.UseLegacyItadKey;
            Country.Text = loaded.Settings.Country;
            Currency.Text = loaded.Settings.Currency;
            UpdateStatus(loaded.ItadConfigured, loaded.LlmKeyConfigured);
            SaveStatus.Text = "已保存。请返回价格分区并刷新。密钥已使用本机用户凭据加密保存。";
        }
        catch (ArgumentException ex) { SaveStatus.Text = ex.Message; }
        catch { SaveStatus.Text = "保存失败，请检查配置与凭据文件是否可写后重试。"; }
        finally { SaveButton.IsEnabled = true; }
    }
}
