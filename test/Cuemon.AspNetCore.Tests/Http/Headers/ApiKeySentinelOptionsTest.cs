using System;
using System.Net;
using Codebelt.Extensions.Xunit;
using Cuemon.Net.Http;
using Xunit;

namespace Cuemon.AspNetCore.Http.Headers;
public class ApiKeySentinelOptionsTest : Test
{
    public ApiKeySentinelOptionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ApiKeySentinelOptions_HeaderNameIsWithWhitespaceOnly_ShouldThrowInvalidOperationException()
    {
        var sut1 = new ApiKeySentinelOptions
        {
            HeaderName = " "
        };
        var sut2 = Assert.Throws<InvalidOperationException>(() => sut1.ValidateOptions());
        var sut3 = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut1));

        Assert.Equal("Operation is not valid due to the current state of the object. (Expression 'Condition.IsNull(HeaderName) || Condition.IsEmpty(HeaderName) || Condition.IsWhiteSpace(HeaderName)')", sut2.Message);
        Assert.Equal("ApiKeySentinelOptions are not in a valid state. (Parameter 'sut1')", sut3.Message);
        Assert.IsType<InvalidOperationException>(sut3.InnerException);
    }

    [Fact]
    public void ApiKeySentinelOptions_HeaderNameIsEmpty_ShouldThrowInvalidOperationException()
    {
        var sut1 = new ApiKeySentinelOptions
        {
            HeaderName = string.Empty
        };
        var sut2 = Assert.Throws<InvalidOperationException>(() => sut1.ValidateOptions());
        var sut3 = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut1));

        Assert.Equal("Operation is not valid due to the current state of the object. (Expression 'Condition.IsNull(HeaderName) || Condition.IsEmpty(HeaderName) || Condition.IsWhiteSpace(HeaderName)')", sut2.Message);
        Assert.Equal("ApiKeySentinelOptions are not in a valid state. (Parameter 'sut1')", sut3.Message);
        Assert.IsType<InvalidOperationException>(sut3.InnerException);
    }

    [Fact]
    public void ApiKeySentinelOptions_HeaderNameIsNull_ShouldThrowInvalidOperationException()
    {
        var sut1 = new ApiKeySentinelOptions
        {
            HeaderName = null
        };
        var sut2 = Assert.Throws<InvalidOperationException>(() => sut1.ValidateOptions());
        var sut3 = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut1));

        Assert.Equal("Operation is not valid due to the current state of the object. (Expression 'Condition.IsNull(HeaderName) || Condition.IsEmpty(HeaderName) || Condition.IsWhiteSpace(HeaderName)')", sut2.Message);
        Assert.Equal("ApiKeySentinelOptions are not in a valid state. (Parameter 'sut1')", sut3.Message);
        Assert.IsType<InvalidOperationException>(sut3.InnerException);
    }

    [Fact]
    public void ApiKeySentinelOptions_ResponseHandlerIsNull_ShouldThrowInvalidOperationException()
    {
        var sut1 = new ApiKeySentinelOptions
        {
            ResponseHandler = null
        };
        var sut2 = Assert.Throws<InvalidOperationException>(() => sut1.ValidateOptions());
        var sut3 = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut1));

        Assert.Equal("Operation is not valid due to the current state of the object. (Expression 'ResponseHandler == null')", sut2.Message);
        Assert.Equal("ApiKeySentinelOptions are not in a valid state. (Parameter 'sut1')", sut3.Message);
        Assert.IsType<InvalidOperationException>(sut3.InnerException);
    }

    [Fact]
    public void ApiKeySentinelOptions_AllowedKeysIsNull_ShouldThrowInvalidOperationException()
    {
        var sut1 = new ApiKeySentinelOptions
        {
            AllowedKeys = null
        };
        var sut2 = Assert.Throws<InvalidOperationException>(() => sut1.ValidateOptions());
        var sut3 = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut1));

        Assert.Equal("Operation is not valid due to the current state of the object. (Expression 'AllowedKeys == null')", sut2.Message);
        Assert.Equal("ApiKeySentinelOptions are not in a valid state. (Parameter 'sut1')", sut3.Message);
        Assert.IsType<InvalidOperationException>(sut3.InnerException);
    }

    [Fact]
    public void ApiKeySentinelOptions_GenericClientStatusCodeIsOutOfRange_ShouldThrowInvalidOperationException()
    {
        var sut1 = new ApiKeySentinelOptions
        {
            GenericClientStatusCode = HttpStatusCode.Ambiguous
        };
        var sut2 = Assert.Throws<InvalidOperationException>(() => sut1.ValidateOptions());
        var sut3 = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut1));

        TestOutput.WriteLine(sut2.Message);


        Assert.Equal("Operation is not valid due to the current state of the object. (Expression '(int)GenericClientStatusCode < 400 || (int)GenericClientStatusCode > 499')", sut2.Message);
        Assert.Equal("ApiKeySentinelOptions are not in a valid state. (Parameter 'sut1')", sut3.Message);
        Assert.IsType<InvalidOperationException>(sut3.InnerException);
    }

    [Fact]
    public void ApiKeySentinelOptions_ShouldHaveDefaultValues()
    {
        var sut = new ApiKeySentinelOptions();

        Assert.NotNull(sut.AllowedKeys);
        Assert.Equal("The requirements of the request was not met.", sut.GenericClientMessage);
        Assert.Equal("The API key specified was rejected.", sut.ForbiddenMessage);
        Assert.Equal(HttpHeaderNames.XApiKey, sut.HeaderName);
        Assert.NotNull(sut.ResponseHandler);
        Assert.False(sut.UseGenericResponse);
    }

    [Theory]
    [InlineData("c0b5bbe2-4a7f-4a5c-9b5e-8f0f1f0e7d11", true)]
    [InlineData("C0B5BBE2-4A7F-4A5C-9B5E-8F0F1F0E7D11", true)] // keys are not case-sensitive
    [InlineData("second-key", true)]
    [InlineData("Second-Key", true)]
    [InlineData("\u00E6r\u00F8", true)]
    [InlineData("\u00C6R\u00D8", true)]
    [InlineData("d0b5bbe2-4a7f-4a5c-9b5e-8f0f1f0e7d11", false)]
    [InlineData("c0b5bbe2-4a7f-4a5c-9b5e-8f0f1f0e7d12", false)]
    [InlineData("c0b5bbe2-4a7f-4a5c-9b5e-8f0f1f0e7d1", false)]
    [InlineData("c0b5bbe2-4a7f-4a5c-9b5e-8f0f1f0e7d110", false)]
    [InlineData("second-\u212Aey", false)] // the Kelvin sign is not the letter K
    [InlineData("\u017Fecond-key", false)] // the long s is not the letter S
    [InlineData("second", false)]
    [InlineData("ar\u00F8", false)]
    public void ResponseHandler_ShouldOnlyAcceptAllowedKeys(string apiKey, bool expected)
    {
        var sut = new ApiKeySentinelOptions();
        sut.AllowedKeys.Add("c0b5bbe2-4a7f-4a5c-9b5e-8f0f1f0e7d11");
        sut.AllowedKeys.Add(null);
        sut.AllowedKeys.Add("");
        sut.AllowedKeys.Add("second-key");
        sut.AllowedKeys.Add("\u00E6r\u00F8");

        using (var response = sut.ResponseHandler(apiKey))
        {
            Assert.Equal(expected ? null : HttpStatusCode.Forbidden, response?.StatusCode);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void ResponseHandler_ShouldReturnBadRequest_WhenKeyIsMissing(string apiKey)
    {
        var sut = new ApiKeySentinelOptions();
        sut.AllowedKeys.Add(apiKey);

        using (var response = sut.ResponseHandler(apiKey))
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public void ResponseHandler_ShouldAcceptAnyKey_WhenNoKeysAreSpecified()
    {
        var sut = new ApiKeySentinelOptions();

        Assert.Null(sut.ResponseHandler("any"));
    }
}
