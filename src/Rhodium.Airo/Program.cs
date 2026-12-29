using System.CommandLine;

return new RootCommand("Builds and tests apps for Rhodium.").Parse(args).Invoke();
