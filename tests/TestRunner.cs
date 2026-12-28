static class TestRunner
{
    [STAThread]
    static void Main(string[] args)
    {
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
