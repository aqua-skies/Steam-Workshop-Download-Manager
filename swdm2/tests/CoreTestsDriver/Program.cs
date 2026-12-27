using Swdm2.TestDrivers;

return args.Contains("--self-test")
    ? ReflectionTestRunner.SelfTest()
    : ReflectionTestRunner.Run(typeof(Swdm2.Core.Tests.Domain.StrongIdsTests).Assembly, "CoreTestsDriver", args);
