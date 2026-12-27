using Swdm2.TestDrivers;

return args.Contains("--self-test")
    ? ReflectionTestRunner.SelfTest()
    : ReflectionTestRunner.Run(typeof(Swdm2.Downloads.Tests.Queue.DownloadStateMachineTests).Assembly, "DownloadsTestsDriver", args);
