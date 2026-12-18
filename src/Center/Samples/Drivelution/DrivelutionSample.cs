namespace Center.Samples.Drivelution;

/// <summary>Windows and Linux only. This library version has no updater for macOS.</summary>
public abstract class DrivelutionSample(string id, int order) : ISample
{
    // The catalog creates the samples before anything calls into the library.
    static DrivelutionSample() => DriverTrace.Adopt();

    public string Id => id;
    public int Order => order;
    public Category Category => Category.Drivelution;
    public Version MinimumLibraryVersion => new(10, 5);
    public bool RequiresServer => false;
    public DriverOutput Output { get; } = new();
    object ISample.Output => Output;
    public abstract Task ExecuteAsync(SampleContext context);

    // Every sample relays the library trace into its own log for the length of the run.
    protected IDisposable Attach(SampleContext context)
    {
        if (!DriverEnvironment.Current.Supported)
            throw new PlatformNotSupportedException(Language.Read("drivelution.shared.unsupported"));
        Output.Reset();
        return DriverTrace.Attach(context.Log);
    }
}
