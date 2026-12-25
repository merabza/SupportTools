using System;
using System.Globalization;
using System.IO;
using AppCliTools.LibDataInput;
using LibAppInstallWork.BuiltPackages;
using Xunit;

namespace SupportTools.Tests.ToolActions;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class RebuildQuestionTests : IDisposable
{
    private readonly bool _answerYesToAll = Inputer.AnswerYesToAll;
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput = Console.Out;

    public RebuildQuestionTests()
    {
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Inputer.AnswerYesToAll = _answerYesToAll;
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
    }

    [Fact]
    public void Ask_WithAllYes_ReturnsTrueWithoutTheConsole()
    {
        // Arrange
        Inputer.AnswerYesToAll = true;

        // Act
        bool result = RebuildQuestion.Ask("Again?");

        // Assert
        Assert.True(result);
        Assert.Contains("Again? (y/n)[n]: Y (yes to all)", _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    //the input of the test host is redirected, so nobody can answer
    [Fact]
    public void Ask_WithRedirectedInput_ReturnsFalseWithoutAsking()
    {
        // Arrange
        Inputer.AnswerYesToAll = false;

        // Act
        bool result = RebuildQuestion.Ask("Again?");

        // Assert
        Assert.False(result);
        Assert.Empty(_consoleOutput.ToString());
    }
}
