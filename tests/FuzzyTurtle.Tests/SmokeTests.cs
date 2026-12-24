using System.Reflection;
using Xunit;

namespace FuzzyTurtle.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void LibraryLoads()
    {
        Assembly library = Assembly.Load("FuzzyTurtle");

        Assert.Equal("FuzzyTurtle", library.GetName().Name);
    }
}
