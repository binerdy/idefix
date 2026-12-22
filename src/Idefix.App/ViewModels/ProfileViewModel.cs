using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Idefix.App.Services;
using Idefix.Core.Settings;

namespace Idefix.App.ViewModels;

public sealed partial class ProfileViewModel : ObservableObject
{
    private readonly AppServices services;
    private ModelListing? lastListing;

    public ProfileViewModel(AppServices services)
    {
        this.services = services;
        this.FirstName = string.Empty;
        this.RootDirectory = string.Empty;
        this.Endpoint = string.Empty;
        this.ApiKey = string.Empty;
        this.ChatModel = string.Empty;
        this.PrePrompt = string.Empty;
        this.Status = string.Empty;
        this.UpdateStatus = string.Empty;
        this.RetiredModelWarning = string.Empty;
        this.EmbeddingModel = string.Empty;
        this.PictureModel = string.Empty;
        this.Load();
    }

    public event EventHandler? LanguageChanged;

    public ReadOnlyCollection<string> Providers { get; } = new([Strings.Get("ProviderOllama"), Strings.Get("ProviderOpenAI"), Strings.Get("ProviderCompatible")]);

    public ReadOnlyCollection<string> Languages { get; } = new([Strings.Get("LanguageSystem"), Strings.Get("LanguageEnglish"), Strings.Get("LanguageGerman")]);

    public ReadOnlyCollection<string> SearchModes { get; } = new([Strings.Get("SearchKeywords"), Strings.Get("SearchKeywordsAndMeaning")]);

    public ObservableCollection<string> AvailableModels { get; } = [];

    public ObservableCollection<string> EmbeddingModels { get; } = [];

    public ObservableCollection<string> PictureModels { get; } = [];

    public string Version { get; } = Strings.Format(
        "VersionFormat",
        typeof(ProfileViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "dev");

    [ObservableProperty]
    public partial string FirstName { get; set; }

    [ObservableProperty]
    public partial string RootDirectory { get; set; }

    [ObservableProperty]
    public partial int ProviderIndex { get; set; }

    [ObservableProperty]
    public partial string Endpoint { get; set; }

    [ObservableProperty]
    public partial string ApiKey { get; set; }

    [ObservableProperty]
    public partial string ChatModel { get; set; }

    [ObservableProperty]
    public partial double MaxContextTokens { get; set; }

    [ObservableProperty]
    public partial string PrePrompt { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsesMeaning))]
    public partial int SearchModeIndex { get; set; }

    [ObservableProperty]
    public partial string EmbeddingModel { get; set; }

    public bool UsesMeaning => this.SearchModeIndex == (int)SearchMode.KeywordsAndMeaning;

    [ObservableProperty]
    public partial bool ReadPictures { get; set; }

    [ObservableProperty]
    public partial string PictureModel { get; set; }

    [ObservableProperty]
    public partial int LanguageIndex { get; set; }

    [ObservableProperty]
    public partial bool NightlyUpdates { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; }

    [ObservableProperty]
    public partial string UpdateStatus { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRetiredModel))]
    public partial string RetiredModelWarning { get; set; }

    public bool HasRetiredModel => !string.IsNullOrEmpty(this.RetiredModelWarning);

    public bool NeedsSetup => !this.services.IsConfigured;

    public void Load()
    {
        var settings = this.services.Settings;
        this.FirstName = settings.FirstName;
        this.RootDirectory = settings.RootDirectory;
        this.ProviderIndex = (int)settings.Llm.Provider;
        this.Endpoint = settings.Llm.Endpoint?.ToString() ?? string.Empty;
        this.ApiKey = settings.Llm.ApiKey;
        this.ChatModel = settings.Llm.ChatModel;
        this.MaxContextTokens = settings.Llm.MaxContextTokens;
        this.PrePrompt = settings.PrePrompt;
        this.SearchModeIndex = (int)settings.Search;
        this.EmbeddingModel = settings.Llm.EmbeddingModel;
        this.ReadPictures = settings.ReadPictures;
        this.PictureModel = settings.Llm.PictureModel;
        this.LanguageIndex = (int)settings.Language;
        this.NightlyUpdates = settings.NightlyUpdates;
        this.UpdateStatus = this.services.UpdateStatusText;
        this.Status = string.Empty;
        this.OnPropertyChanged(nameof(this.NeedsSetup));
    }

    public void ApplyPickedRoot(string path) => this.RootDirectory = path;

    [RelayCommand]
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Any provider error is shown next to the button.")]
    public async Task DiscoverModelsAsync()
    {
        this.IsBusy = true;
        try
        {
            var listing = await this.services.Models.ListModelsAsync(this.BuildLlm(), CancellationToken.None);
            this.ShowModels(listing);
            this.Status = Strings.Format("ModelsFoundFormat", listing.Models.Count);
        }
        catch (Exception ex)
        {
            this.Status = Strings.Format("ModelsFailedFormat", ex.Message);
        }
        finally
        {
            this.IsBusy = false;
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "An unreachable provider must not disturb opening the profile.")]
    public async Task RefreshModelsAsync()
    {
        if (!this.services.IsConfigured || this.IsBusy)
        {
            return;
        }

        this.IsBusy = true;
        try
        {
            this.ShowModels(await this.services.Models.ListModelsAsync(this.services.Settings.Llm, CancellationToken.None));
        }
        catch (Exception)
        {
            this.lastListing = null;
        }
        finally
        {
            this.IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        var previousLanguage = this.services.Settings.Language;
        var settings = this.services.Settings with
        {
            FirstName = this.FirstName.Trim(),
            RootDirectory = this.RootDirectory.Trim(),
            Llm = this.BuildLlm(),
            PrePrompt = this.PrePrompt,
            Search = (SearchMode)this.SearchModeIndex,
            ReadPictures = this.ReadPictures,
            Language = (AppLanguage)this.LanguageIndex,
            NightlyUpdates = this.NightlyUpdates,
        };

        await this.services.UpdateSettingsAsync(settings);
        this.Status = Strings.Get("Saved");
        this.UpdateRetiredModelWarning();
        this.OnPropertyChanged(nameof(this.NeedsSetup));
        if (previousLanguage != settings.Language)
        {
            this.LanguageChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [RelayCommand]
    public async Task CheckUpdatesAsync()
    {
        this.UpdateStatus = string.Empty;
        this.UpdateStatus = await this.services.CheckForUpdatesAsync();
    }

    private static bool IsEmbeddingModel(string model) => model.Contains("embed", StringComparison.OrdinalIgnoreCase);

    private static bool IsTextRecognitionModel(string model) => model.Contains("ocr", StringComparison.OrdinalIgnoreCase);

    private static void Refill(ObservableCollection<string> target, IEnumerable<string> models)
    {
        target.Clear();
        foreach (var model in models)
        {
            target.Add(model);
        }
    }

    private static int ContextTokens(double value) =>
        double.IsNaN(value) || value < 1_000 ? LlmSettings.DefaultContextTokens : (int)Math.Min(value, int.MaxValue);

    private void ShowModels(ModelListing listing)
    {
        // Refilling the items of an editable ComboBox clears its text, which would wipe the chosen model.
        var (chat, embedding, picture) = (this.ChatModel, this.EmbeddingModel, this.PictureModel);
        var embedders = listing.Models.Where(IsEmbeddingModel).ToList();
        var readers = listing.Models.Except(embedders).ToList();
        var talkers = readers.Where(m => !IsTextRecognitionModel(m)).ToList();
        Refill(this.AvailableModels, talkers.Count > 0 ? talkers : listing.Models);
        Refill(this.EmbeddingModels, embedders.Count > 0 ? embedders : listing.Models);
        Refill(this.PictureModels, readers);
        (this.ChatModel, this.EmbeddingModel, this.PictureModel) = (chat, embedding, picture);
        if (!string.IsNullOrWhiteSpace(this.Endpoint) && this.BuildLlm().EffectiveEndpoint != listing.Endpoint)
        {
            this.Endpoint = listing.Endpoint.ToString();
        }

        this.lastListing = listing;
        this.UpdateRetiredModelWarning();
    }

    private void UpdateRetiredModelWarning()
    {
        var settings = this.services.Settings;
        var saved = settings.Llm;
        var sameProvider = this.lastListing is { } listing
            && (listing.Endpoint == saved.EffectiveEndpoint || listing.Endpoint == new Uri(saved.EffectiveEndpoint, "v1/"));
        List<string> inUse = [saved.ChatModel];
        if (settings.Search == SearchMode.KeywordsAndMeaning)
        {
            inUse.Add(saved.EmbeddingModel);
        }

        if (settings.ReadPictures)
        {
            inUse.Add(saved.EffectivePictureModel);
        }

        var retired = sameProvider ? inUse.FirstOrDefault(this.lastListing!.HasRetired) : null;
        this.RetiredModelWarning = retired is null ? string.Empty : Strings.Format("ModelRetiredFormat", retired);
    }

    private LlmSettings BuildLlm()
    {
        var endpoint = Uri.TryCreate(this.Endpoint.Trim(), UriKind.Absolute, out var parsed) ? LlmSettings.AsBaseAddress(parsed) : null;
        return new LlmSettings((LlmProviderKind)this.ProviderIndex, endpoint, this.ApiKey.Trim(), this.ChatModel.Trim(), ContextTokens(this.MaxContextTokens), this.EmbeddingModel.Trim(), this.PictureModel.Trim());
    }
}
