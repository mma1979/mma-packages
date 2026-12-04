using Mma.Common;
using Mma.Common.Helpers;
using Mma.Common.Infrastructure;
using NUnit.Framework;

namespace Mma.Packages.Tests;

[TestFixture]
public class ResultAndWildcardTests
{
    [Test]
    public void Result_SuccessAndFailure_PreserveStateAndError()
    {
        var ok = Result.Success("payload");
        Assert.That(ok.IsSuccess, Is.True);
        Assert.That(ok.Value, Is.EqualTo("payload"));

        var err = Error.NotFound("ITEM_NOT_FOUND", "Item was not found");
        var fail = Result.Failure<string>(err);
        Assert.That(fail.IsFailure, Is.True);
        Assert.That(fail.Error.Code, Is.EqualTo("ITEM_NOT_FOUND"));
        Assert.That(fail.Error.Type, Is.EqualTo(ErrorType.NotFound));
    }

    [TestCase("orders:*", "orders:read", true)]
    [TestCase("orders:read", "orders:read", true)]
    [TestCase("orders:read", "orders:write", false)]
    [TestCase("*", "anything:at:all", true)]
    public void WildcardHelper_IsMatch_EvaluatesPatterns(string pattern, string input, bool expected)
    {
        Assert.That(WildcardHelper.IsMatch(pattern, input), Is.EqualTo(expected));
    }
}
