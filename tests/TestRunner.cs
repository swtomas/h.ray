static class TestRunner
{
    [STAThread]
    static void Main(string[] args)
    {
        GeoCategories.Current = new(Path.GetFullPath("tests/output/fixtures"));
        if (args.FirstOrDefault() == "--geo")
        {
            GeoTests.Live().GetAwaiter().GetResult();
            return;
        }
        GeoTests.Prepare();
        switch (args.FirstOrDefault())
        {
            case "--profiles": Tests.Profiles(); break;
            case "--preview": MainWindow.Preview(); break;
            case "--offline": Tests.Offline(); break;
            case "--test": case null: Tests.Run(); break;
            default: throw new ArgumentException("Unknown test command");
        }
    }
}
