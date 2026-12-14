using System.Runtime.CompilerServices;

// Lets the test assemblies call "internal" engine methods to set up a board quickly.
[assembly: InternalsVisibleTo("DuelChaos.Engine.Tests")]
[assembly: InternalsVisibleTo("DuelChaos.Tests.Support")]
