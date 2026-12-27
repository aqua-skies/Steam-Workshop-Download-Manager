using Swdm2.TestDrivers;

return args.Contains("--self-test")
    ? ReflectionTestRunner.SelfTest()
    : ReflectionTestRunner.Run(typeof(Swdm2.Steam.Tests.Web.HttpClientFactoryTests).Assembly, "SteamTestsDriver", args);
