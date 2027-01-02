using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Diagnostics;
using Codebelt.Extensions.Xunit;
using Cuemon.Resilience.Assets;
using Xunit;

namespace Cuemon.Resilience;
[Collection(nameof(TransientOperation))]
public class TransientOperationTest : Test
{
    private readonly ConcurrentDictionary<Guid, int> _retryTracker = new ConcurrentDictionary<Guid, int>();
    private readonly ConcurrentDictionary<Guid, TransientFaultEvidence> _transientFaultTracker = new ConcurrentDictionary<Guid, TransientFaultEvidence>();

    private const string ExpectedResult = "OK";
    private const int ExpectedRetryAttempts = 2;
    private static readonly TimeSpan Jitter = TimeSpan.FromSeconds(Generate.RandomNumber(7, 15));
    private const int NormalRunIncrement = 1;
    private const int DescriptiveExceptionCauseIncrement = 1;
    private static readonly TimeSpan ExpectedRecoveryWaitTime = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ExpectedMaximumAllowedLatency = TimeSpan.FromMilliseconds(500);

    public TransientOperationTest(ITestOutputHelper output) : base(output)
    {
        TransientOperation.FaultCallback = evidence => RetryTrackerCallback(evidence, _transientFaultTracker);
        TransientOperationOptionsCallback = o =>
        {
            o.DetectionStrategy = DetectionStrategyCallback;
            o.RetryAttempts = ExpectedRetryAttempts;
            o.RetryStrategy = RetryStrategyCallback;
        };
    }

    private static void RetryTrackerCallback(TransientFaultEvidence tfe, ConcurrentDictionary<Guid, TransientFaultEvidence> transientFaultTracker)
    {
        var indexOfId = Array.FindIndex(tfe.Descriptor.Parameters, name => name.Equals("id", StringComparison.OrdinalIgnoreCase));
        if (indexOfId >= 0 && tfe.Descriptor.Arguments[indexOfId] is Guid oId)
        {
            transientFaultTracker.TryAdd(oId, tfe);
        }
    }

    private bool DetectionStrategyCallback(Exception ex)
    {
        return ex is HttpRequestException;
    }

    private TimeSpan RetryStrategyCallback(int retry)
    {
        return ExpectedRecoveryWaitTime;
    }

    private Action<TransientOperationOptions> TransientOperationOptionsCallback { get; }

    private void LatencyOperationOptionsCallback(TransientOperationOptions options)
    {
        TransientOperationOptionsCallback(options);
        options.MaximumAllowedLatency = ExpectedMaximumAllowedLatency;
    }

    [Fact]
    public void WithFunc_ShouldBypassTransientFaultHandling()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = TimeMeasure.WithFunc(() => TransientOperation.WithFunc(FuncTransientOperation.MethodThatReturnsOkString, id, _retryTracker, TransientOperationOptionsCallback));

        Assert.Equal(0, (int)profiler.Elapsed.TotalSeconds);
        Assert.Equal(ExpectedResult, profiler.Result);
        Assert.Equal(0, _retryTracker[id]);
    }

    [Fact]
    public void WithFunc_ShouldTriggerRetryAndSucceed()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = TimeMeasure.WithFunc(() => TransientOperation.WithFunc(FuncTransientOperation.FailUntilExpectedRetryAttemptsIsReached, id, ExpectedRetryAttempts, _retryTracker, TransientOperationOptionsCallback));

        Assert.Equal(ExpectedResult, profiler.Result);
        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
    }

    [Fact]
    public void WithFunc_ShouldTriggerTransientFaultException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = TimeMeasure.WithAction(() =>
        {
            var aex = Assert.Throws<AggregateException>(() => TransientOperation.WithFunc(FuncTransientOperation.TriggerTransientFaultException, id, _retryTracker, TransientOperationOptionsCallback));
            Assert.IsType<TransientFaultException>(aex.InnerExceptions.First());
            Assert.Equal(NormalRunIncrement + ExpectedRetryAttempts + DescriptiveExceptionCauseIncrement, aex.InnerExceptions.Count);
        });

        var tfe = _transientFaultTracker.Single(pair => pair.Key == id).Value;
        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
        Assert.Equal((int)TimeSpan.FromSeconds(ExpectedRetryAttempts).TotalSeconds, (int)tfe.TotalRecoveryWaitTime.TotalSeconds);
        Assert.Equal((int)ExpectedRecoveryWaitTime.TotalSeconds, (int)tfe.RecoveryWaitTime.TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, tfe.Attempts);

        TestOutput.WriteLine(tfe.ToString());
    }

    [Fact]
    public void WithFunc_ShouldTriggerLatencyException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = TimeMeasure.WithAction(() =>
        {
            var aex = Assert.Throws<AggregateException>(() => TransientOperation.WithFunc(FuncTransientOperation.TriggerLatencyException, id, _retryTracker, LatencyOperationOptionsCallback));
            Assert.IsType<LatencyException>(aex.InnerExceptions.First());
            Assert.Equal(NormalRunIncrement + DescriptiveExceptionCauseIncrement, aex.InnerExceptions.Count);
            TestOutput.WriteLine(aex.ToString());
        });

        Assert.True(ExpectedMaximumAllowedLatency < profiler.Elapsed, "ExpectedMaximumAllowedLatency < profiler.Elapsed");
    }

    [Fact]
    public void WithFunc_ShouldTriggerInvalidOperationException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = TimeMeasure.WithAction(() =>
        {
            var aex = Assert.Throws<AggregateException>(() => TransientOperation.WithFunc(FuncTransientOperation.FailWithNonTransientFaultException, id, ExpectedRetryAttempts, _retryTracker, TransientOperationOptionsCallback));
            Assert.IsType<InvalidOperationException>(aex.InnerExceptions.First());

            TestOutput.WriteLine(aex.ToString());
        });

        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
    }

    [Fact]
    public void WithAction_ShouldBypassTransientFaultHandling()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = TimeMeasure.WithAction(() => TransientOperation.WithAction(ActionTransientOperation.MethodThatReturnsOkString, id, _retryTracker, TransientOperationOptionsCallback));

        Assert.Equal(0, (int)profiler.Elapsed.TotalSeconds);
        Assert.Equal(0, _retryTracker[id]);
    }

    [Fact]
    public void WithAction_ShouldTriggerRetryAndSucceed()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = TimeMeasure.WithAction(() => TransientOperation.WithAction(ActionTransientOperation.FailUntilExpectedRetryAttemptsIsReached, id, ExpectedRetryAttempts, _retryTracker, TransientOperationOptionsCallback));

        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
    }

    [Fact]
    public void WithAction_ShouldTriggerTransientFaultException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = TimeMeasure.WithAction(() =>
        {
            var aex = Assert.Throws<AggregateException>(() => TransientOperation.WithAction(ActionTransientOperation.TriggerTransientFaultException, id, _retryTracker, TransientOperationOptionsCallback));
            Assert.IsType<TransientFaultException>(aex.InnerExceptions.First());
            Assert.Equal(NormalRunIncrement + ExpectedRetryAttempts + DescriptiveExceptionCauseIncrement, aex.InnerExceptions.Count);
        });

        var tfe = _transientFaultTracker.Single(pair => pair.Key == id).Value;
        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
        Assert.Equal((int)TimeSpan.FromSeconds(ExpectedRetryAttempts).TotalSeconds, (int)tfe.TotalRecoveryWaitTime.TotalSeconds);
        Assert.Equal((int)ExpectedRecoveryWaitTime.TotalSeconds, (int)tfe.RecoveryWaitTime.TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, tfe.Attempts);

        TestOutput.WriteLine(tfe.ToString());
    }

    [Fact]
    public void WithAction_ShouldTriggerLatencyException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = TimeMeasure.WithAction(() =>
        {
            var aex = Assert.Throws<AggregateException>(() => TransientOperation.WithAction(ActionTransientOperation.TriggerLatencyException, id, _retryTracker, LatencyOperationOptionsCallback));
            Assert.IsType<LatencyException>(aex.InnerExceptions.First());
            Assert.Equal(NormalRunIncrement + DescriptiveExceptionCauseIncrement, aex.InnerExceptions.Count);
            TestOutput.WriteLine(aex.ToString());
        });

        Assert.True(ExpectedMaximumAllowedLatency < profiler.Elapsed, "ExpectedMaximumAllowedLatency < profiler.Elapsed");
    }

    [Fact]
    public void WithAction_ShouldTriggerInvalidOperationException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = TimeMeasure.WithAction(() =>
        {
            var aex = Assert.Throws<AggregateException>(() => TransientOperation.WithAction(ActionTransientOperation.FailWithNonTransientFaultException, id, ExpectedRetryAttempts, _retryTracker, TransientOperationOptionsCallback));
            Assert.IsType<InvalidOperationException>(aex.InnerExceptions.First());

            TestOutput.WriteLine(aex.ToString());
        });

        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
    }

    [Fact]
    public async Task WithActionAsync_ShouldBypassTransientFaultHandling()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = await TimeMeasure.WithActionAsync(ct => TransientOperation.WithActionAsync(AsyncActionTransientOperation.MethodThatReturnsOkStringAsync, id, _retryTracker, TransientOperationOptionsCallback));

        Assert.Equal(0, (int)profiler.Elapsed.TotalSeconds);
        Assert.Equal(0, _retryTracker[id]);
    }

    [Fact]
    public async Task WithActionAsync_ShouldTriggerRetryAndSucceed()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = await TimeMeasure.WithActionAsync(ct => TransientOperation.WithActionAsync(AsyncActionTransientOperation.FailUntilExpectedRetryAttemptsIsReachedAsync, id, ExpectedRetryAttempts, _retryTracker, TransientOperationOptionsCallback));

        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
    }

    [Fact]
    public async Task WithActionAsync_ShouldTriggerTransientFaultException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = await TimeMeasure.WithActionAsync(async ct =>
        {
            var aex = await Assert.ThrowsAsync<AggregateException>(() => TransientOperation.WithActionAsync(AsyncActionTransientOperation.TriggerTransientFaultExceptionAsync, id, _retryTracker, TransientOperationOptionsCallback));
            Assert.IsType<TransientFaultException>(aex.InnerExceptions.First());
            Assert.Equal(NormalRunIncrement + ExpectedRetryAttempts + DescriptiveExceptionCauseIncrement, aex.InnerExceptions.Count);
        });

        var tfe = _transientFaultTracker.Single(pair => pair.Key == id).Value;
        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
        Assert.Equal((int)TimeSpan.FromSeconds(ExpectedRetryAttempts).TotalSeconds, (int)tfe.TotalRecoveryWaitTime.TotalSeconds);
        Assert.Equal((int)ExpectedRecoveryWaitTime.TotalSeconds, (int)tfe.RecoveryWaitTime.TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, tfe.Attempts);

        TestOutput.WriteLine(tfe.ToString());
    }

    [Fact]
    public async Task WithActionAsync_ShouldTriggerLatencyException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = await TimeMeasure.WithActionAsync(async ct =>
        {
            var aex = await Assert.ThrowsAsync<AggregateException>(() => TransientOperation.WithActionAsync(AsyncActionTransientOperation.TriggerLatencyExceptionAsync, id, _retryTracker, LatencyOperationOptionsCallback));

            TestOutput.WriteLine(aex.ToString());

            Assert.IsType<LatencyException>(aex.InnerExceptions.First());

            var low = NormalRunIncrement + DescriptiveExceptionCauseIncrement;
            Assert.InRange(aex.InnerExceptions.Count, low, low + 1); // expect 2 - allow 3 in rare cases
            TestOutput.WriteLine(aex.ToString());
        });

        Assert.True(ExpectedMaximumAllowedLatency < profiler.Elapsed, "ExpectedMaximumAllowedLatency < profiler.Elapsed");
    }

    [Fact]
    public async Task WithActionAsync_ShouldTriggerInvalidOperationException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = await TimeMeasure.WithActionAsync(async ct =>
        {
            var aex = await Assert.ThrowsAsync<AggregateException>(() => TransientOperation.WithActionAsync(AsyncActionTransientOperation.FailWithNonTransientFaultExceptionAsync, id, ExpectedRetryAttempts, _retryTracker, TransientOperationOptionsCallback));
            Assert.IsType<InvalidOperationException>(aex.InnerExceptions.First());

            TestOutput.WriteLine(aex.ToString());
        });

        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
    }

    [Fact]
    public async Task WithFuncAsync_ShouldTriggerRetryAndSucceedAsync()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = await TimeMeasure.WithFuncAsync(ct => TransientOperation.WithFuncAsync(AsyncFuncTransientOperation.FailUntilExpectedRetryAttemptsIsReachedAsync, id, ExpectedRetryAttempts, _retryTracker, TransientOperationOptionsCallback));

        Assert.Equal(ExpectedResult, profiler.Result);
        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
    }

    [Fact]
    public async Task WithFuncAsync_ShouldTriggerTransientFaultException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = await TimeMeasure.WithActionAsync(async ct =>
        {
            var aex = await Assert.ThrowsAsync<AggregateException>(() => TransientOperation.WithFuncAsync(AsyncFuncTransientOperation.TriggerTransientFaultExceptionAsync, id, _retryTracker, TransientOperationOptionsCallback));
            Assert.IsType<TransientFaultException>(aex.InnerExceptions.First());
            Assert.Equal(NormalRunIncrement + ExpectedRetryAttempts + DescriptiveExceptionCauseIncrement, aex.InnerExceptions.Count);
        });

        var tfe = _transientFaultTracker.Single(pair => pair.Key == id).Value;
        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
        Assert.Equal((int)TimeSpan.FromSeconds(ExpectedRetryAttempts).TotalSeconds, (int)tfe.TotalRecoveryWaitTime.TotalSeconds);
        Assert.Equal((int)ExpectedRecoveryWaitTime.TotalSeconds, (int)tfe.RecoveryWaitTime.TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, tfe.Attempts);

        TestOutput.WriteLine(tfe.ToString());
    }

    [Fact]
    public async Task WithFuncAsync_ShouldTriggerLatencyException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = await TimeMeasure.WithActionAsync(async ct =>
        {
            var aex = await Assert.ThrowsAsync<AggregateException>(() => TransientOperation.WithFuncAsync(AsyncFuncTransientOperation.TriggerLatencyExceptionAsync, id, _retryTracker, LatencyOperationOptionsCallback));
            Assert.IsType<LatencyException>(aex.InnerExceptions.First());
            Assert.Equal(NormalRunIncrement + DescriptiveExceptionCauseIncrement, aex.InnerExceptions.Count);
            TestOutput.WriteLine(aex.ToString());
        });

        Assert.True(ExpectedMaximumAllowedLatency < profiler.Elapsed, "ExpectedMaximumAllowedLatency < profiler.Elapsed");
    }

    [Fact]
    public async Task WithFuncAsync_ShouldTriggerInvalidOperationException()
    {
        var id = Guid.NewGuid();
        _retryTracker.TryAdd(id, -1);

        var profiler = await TimeMeasure.WithActionAsync(async ct =>
        {
            var aex = await Assert.ThrowsAsync<AggregateException>(() => TransientOperation.WithFuncAsync(AsyncFuncTransientOperation.FailWithNonTransientFaultExceptionAsync, id, ExpectedRetryAttempts, _retryTracker, TransientOperationOptionsCallback));
            Assert.IsType<InvalidOperationException>(aex.InnerExceptions.First());

            TestOutput.WriteLine(aex.ToString());
        });

        TestOutput.WriteLine($"Profiler: {profiler.Elapsed.TotalSeconds} seconds.");

        Assert.InRange(profiler.Elapsed.TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) - Jitter).TotalSeconds, (TimeSpan.FromSeconds(ExpectedRetryAttempts) + Jitter).TotalSeconds);
        Assert.Equal(ExpectedRetryAttempts, _retryTracker[id]);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 3)]
    public async Task Operations_ShouldOnlyBeRetried_WhenRecoveryIsEnabled(bool enableRecovery, int expectedInvocations)
    {
        var invocations = 0;
        var retryStrategyCalls = 0;
        var detectionStrategyCalls = 0;
        var faultCallbacks = new List<TransientFaultEvidence>();
        TransientOperation.FaultCallback = evidence => faultCallbacks.Add(evidence);

        var expectedActionEx = new InvalidOperationException("action-failure");
        var expectedFuncEx = new InvalidOperationException("func-failure");
        var expectedAsyncActionEx = new InvalidOperationException("async-action-failure");
        var expectedAsyncFuncEx = new InvalidOperationException("async-func-failure");

        Verify(Record.Exception(() => TransientOperation.WithAction(() => Fail(expectedActionEx), Setup)), expectedActionEx);
        Verify(Record.Exception(() => TransientOperation.WithFunc(() => Fail(expectedFuncEx), Setup)), expectedFuncEx);
        Verify(await Record.ExceptionAsync(() => TransientOperation.WithActionAsync(_ => FailAsync(expectedAsyncActionEx), Setup)), expectedAsyncActionEx);
        Verify(await Record.ExceptionAsync(() => TransientOperation.WithFuncAsync(_ => FailAsync(expectedAsyncFuncEx), Setup)), expectedAsyncFuncEx);

        void Setup(TransientOperationOptions options)
        {
            options.EnableRecovery = enableRecovery;
            options.RetryAttempts = 2;
            options.RetryStrategy = _ =>
            {
                retryStrategyCalls++;
                return TimeSpan.Zero;
            };
            options.DetectionStrategy = _ =>
            {
                detectionStrategyCalls++;
                return true;
            };
        }

        void Verify(Exception exception, InvalidOperationException expectedOriginal)
        {
            Assert.NotNull(exception);
            Assert.Equal(expectedInvocations, invocations);

            if (enableRecovery)
            {
                var aggregate = Assert.IsType<AggregateException>(exception);
                Assert.Equal(expectedInvocations + 1, aggregate.InnerExceptions.Count);
                var transientFault = Assert.IsType<TransientFaultException>(aggregate.InnerExceptions[0]);
                Assert.Equal(2, transientFault.Evidence.Attempts);
                Assert.All(aggregate.InnerExceptions.Skip(1), inner => Assert.Same(expectedOriginal, inner));
                Assert.Single(faultCallbacks);
                Assert.True(retryStrategyCalls > 0);
                Assert.Equal(expectedInvocations, detectionStrategyCalls);
            }
            else
            {
                Assert.Same(expectedOriginal, exception);
                Assert.Empty(faultCallbacks);
                Assert.Equal(0, retryStrategyCalls);
                Assert.Equal(0, detectionStrategyCalls);
            }

            invocations = 0;
            retryStrategyCalls = 0;
            detectionStrategyCalls = 0;
            faultCallbacks.Clear();
        }

        int Fail(InvalidOperationException toThrow)
        {
            invocations++;
            throw toThrow;
        }

        async Task<int> FailAsync(InvalidOperationException toThrow)
        {
            await Task.Yield();
            return Fail(toThrow);
        }
    }

    [Fact]
    public async Task Operations_ShouldInvokeOnceAndReturnResult_WhenRecoveryIsDisabledAndOperationSucceeds()
    {
        var actionCalls = 0;
        var funcCalls = 0;
        var asyncActionCalls = 0;
        var asyncFuncCalls = 0;
        var retryStrategyCalls = 0;
        var detectionStrategyCalls = 0;
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        void Setup(TransientOperationOptions options)
        {
            options.EnableRecovery = false;
            options.RetryAttempts = 3;
            options.RetryStrategy = _ =>
            {
                retryStrategyCalls++;
                return TimeSpan.FromMinutes(1);
            };
            options.DetectionStrategy = _ =>
            {
                detectionStrategyCalls++;
                return true;
            };
        }

        TransientOperation.WithAction(arg => actionCalls += arg, 1, Setup);
        var funcResult = TransientOperation.WithFunc(arg =>
        {
            funcCalls++;
            return arg * 2;
        }, 21, Setup);
        await TransientOperation.WithActionAsync((arg, ct) =>
        {
            asyncActionCalls += arg;
            return Task.CompletedTask;
        }, 1, Setup);
        var asyncFuncResult = await TransientOperation.WithFuncAsync((arg, ct) =>
        {
            asyncFuncCalls++;
            return Task.FromResult(arg * 2);
        }, 21, Setup);

        Assert.Equal(1, actionCalls);
        Assert.Equal(1, funcCalls);
        Assert.Equal(42, funcResult);
        Assert.Equal(1, asyncActionCalls);
        Assert.Equal(1, asyncFuncCalls);
        Assert.Equal(42, asyncFuncResult);
        Assert.Equal(0, retryStrategyCalls);
        Assert.Equal(0, detectionStrategyCalls);
        Assert.Equal(0, faultCallbackCount);
    }

    [Fact]
    public async Task Operations_ShouldPropagateOriginalExceptionDirectly_WhenRecoveryIsDisabledAndFaultIsNonTransient()
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        void Setup(TransientOperationOptions options)
        {
            options.EnableRecovery = false;
            options.RetryAttempts = 2;
            options.RetryStrategy = _ => TimeSpan.Zero;
            options.DetectionStrategy = _ => false;
        }

        var actionInvocations = 0;
        var actionEx = new ArgumentException("action");
        var caughtAction = Assert.Throws<ArgumentException>(() => TransientOperation.WithAction(() =>
        {
            actionInvocations++;
            throw actionEx;
        }, Setup));
        Assert.Same(actionEx, caughtAction);
        Assert.Equal(1, actionInvocations);

        var funcInvocations = 0;
        var funcEx = new ArgumentException("func");
        var caughtFunc = Assert.Throws<ArgumentException>(() => TransientOperation.WithFunc<int>(() =>
        {
            funcInvocations++;
            throw funcEx;
        }, Setup));
        Assert.Same(funcEx, caughtFunc);
        Assert.Equal(1, funcInvocations);

        var asyncActionInvocations = 0;
        var asyncActionEx = new ArgumentException("async-action");
        var caughtAsyncAction = await Assert.ThrowsAsync<ArgumentException>(() => TransientOperation.WithActionAsync(_ =>
        {
            asyncActionInvocations++;
            throw asyncActionEx;
        }, Setup));
        Assert.Same(asyncActionEx, caughtAsyncAction);
        Assert.Equal(1, asyncActionInvocations);

        var asyncFuncInvocations = 0;
        var asyncFuncEx = new ArgumentException("async-func");
        var caughtAsyncFunc = await Assert.ThrowsAsync<ArgumentException>(() => TransientOperation.WithFuncAsync<int>(_ =>
        {
            asyncFuncInvocations++;
            throw asyncFuncEx;
        }, Setup));
        Assert.Same(asyncFuncEx, caughtAsyncFunc);
        Assert.Equal(1, asyncFuncInvocations);

        Assert.Equal(0, faultCallbackCount);
    }

    [Fact]
    public async Task Operations_ShouldRecoverDeterministically_WhenRecoveryIsEnabledAndTransientFailuresSucceedOnRetry()
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;
        var observedDelays = new List<int>();

        void Setup(TransientOperationOptions options)
        {
            options.EnableRecovery = true;
            options.RetryAttempts = 2;
            options.RetryStrategy = attempt =>
            {
                observedDelays.Add(attempt);
                return TimeSpan.Zero;
            };
            options.DetectionStrategy = ex => ex is TimeoutException;
        }

        var actionAttempts = 0;
        TransientOperation.WithAction(() =>
        {
            actionAttempts++;
            if (actionAttempts < 3) { throw new TimeoutException($"attempt {actionAttempts}"); }
        }, Setup);
        Assert.Equal(3, actionAttempts);
        Assert.Equal(new[] { 0, 1, 2 }, observedDelays);
        observedDelays.Clear();

        var funcAttempts = 0;
        var funcResult = TransientOperation.WithFunc(() =>
        {
            funcAttempts++;
            if (funcAttempts < 3) { throw new TimeoutException($"attempt {funcAttempts}"); }
            return "recovered-sync";
        }, Setup);
        Assert.Equal("recovered-sync", funcResult);
        Assert.Equal(3, funcAttempts);
        Assert.Equal(new[] { 0, 1, 2 }, observedDelays);
        observedDelays.Clear();

        var asyncActionAttempts = 0;
        await TransientOperation.WithActionAsync(async _ =>
        {
            await Task.Yield();
            asyncActionAttempts++;
            if (asyncActionAttempts < 3) { throw new TimeoutException($"attempt {asyncActionAttempts}"); }
        }, Setup);
        Assert.Equal(3, asyncActionAttempts);
        Assert.Equal(new[] { 0, 1, 2 }, observedDelays);
        observedDelays.Clear();

        var asyncFuncAttempts = 0;
        var asyncFuncResult = await TransientOperation.WithFuncAsync(async _ =>
        {
            await Task.Yield();
            asyncFuncAttempts++;
            if (asyncFuncAttempts < 3) { throw new TimeoutException($"attempt {asyncFuncAttempts}"); }
            return "recovered-async";
        }, Setup);
        Assert.Equal("recovered-async", asyncFuncResult);
        Assert.Equal(3, asyncFuncAttempts);
        Assert.Equal(new[] { 0, 1, 2 }, observedDelays);
        Assert.Equal(0, faultCallbackCount);
    }

    [Fact]
    public async Task Operations_ShouldWrapNonTransientExceptionInAggregateExceptionWithoutRetrying_WhenRecoveryIsEnabled()
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        void Setup(TransientOperationOptions options)
        {
            options.EnableRecovery = true;
            options.RetryAttempts = 3;
            options.RetryStrategy = _ => TimeSpan.Zero;
            options.DetectionStrategy = ex => ex is TimeoutException;
        }

        var actionInvocations = 0;
        var actionEx = new InvalidOperationException("non-transient-action");
        var actionAgg = Assert.Throws<AggregateException>(() => TransientOperation.WithAction(() =>
        {
            actionInvocations++;
            throw actionEx;
        }, Setup));
        Assert.Equal(1, actionInvocations);
        Assert.Same(actionEx, Assert.Single(actionAgg.InnerExceptions));

        var funcInvocations = 0;
        var funcEx = new InvalidOperationException("non-transient-func");
        var funcAgg = Assert.Throws<AggregateException>(() => TransientOperation.WithFunc<int>(() =>
        {
            funcInvocations++;
            throw funcEx;
        }, Setup));
        Assert.Equal(1, funcInvocations);
        Assert.Same(funcEx, Assert.Single(funcAgg.InnerExceptions));

        var asyncActionInvocations = 0;
        var asyncActionEx = new InvalidOperationException("non-transient-async-action");
        var asyncActionAgg = await Assert.ThrowsAsync<AggregateException>(() => TransientOperation.WithActionAsync(_ =>
        {
            asyncActionInvocations++;
            throw asyncActionEx;
        }, Setup));
        Assert.Equal(1, asyncActionInvocations);
        Assert.Same(asyncActionEx, Assert.Single(asyncActionAgg.InnerExceptions));

        var asyncFuncInvocations = 0;
        var asyncFuncEx = new InvalidOperationException("non-transient-async-func");
        var asyncFuncAgg = await Assert.ThrowsAsync<AggregateException>(() => TransientOperation.WithFuncAsync<int>(_ =>
        {
            asyncFuncInvocations++;
            throw asyncFuncEx;
        }, Setup));
        Assert.Equal(1, asyncFuncInvocations);
        Assert.Same(asyncFuncEx, Assert.Single(asyncFuncAgg.InnerExceptions));

        Assert.Equal(0, faultCallbackCount);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AsyncOperations_ShouldThrowOperationCanceledExceptionBeforeExecution_WhenTokenIsAlreadyCanceled(bool enableRecovery, bool isTransientFault)
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        using (var cts = new CancellationTokenSource())
        {
            cts.Cancel();

            await VerifyAsync(setup => TransientOperation.WithActionAsync(ct =>
            {
                throw new InvalidOperationException("Operation must not execute when token is already canceled.");
            }, setup), cts.Token);

            await VerifyAsync(setup => TransientOperation.WithFuncAsync<int>(ct =>
            {
                throw new InvalidOperationException("Operation must not execute when token is already canceled.");
            }, setup), cts.Token);
        }

        Assert.Equal(0, faultCallbackCount);

        async Task VerifyAsync(Func<Action<AsyncTransientOperationOptions>, Task> invoke, CancellationToken token)
        {
            var retryStrategyCalls = 0;
            var detectionStrategyCalls = 0;

            var task = invoke(o =>
            {
                o.EnableRecovery = enableRecovery;
                o.CancellationToken = token;
                o.RetryAttempts = 2;
                o.RetryStrategy = _ =>
                {
                    retryStrategyCalls++;
                    return TimeSpan.FromMinutes(5);
                };
                o.DetectionStrategy = _ =>
                {
                    detectionStrategyCalls++;
                    return isTransientFault;
                };
            });

            var ex = await Assert.ThrowsAsync<OperationCanceledException>(() => task);
            Assert.True(task.IsCanceled);
            Assert.Equal(token, ex.CancellationToken);
            Assert.Equal(0, retryStrategyCalls);
            Assert.Equal(0, detectionStrategyCalls);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AsyncOperations_ShouldPropagateOperationCanceledExceptionDirectly_WhenCanceledDuringExecution(bool enableRecovery, bool isTransientFault)
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        await VerifyAsync((body, setup) => TransientOperation.WithActionAsync(body, setup));
        await VerifyAsync((body, setup) => TransientOperation.WithFuncAsync(async ct =>
        {
            await body(ct).ConfigureAwait(false);
            return 42;
        }, setup));

        Assert.Equal(0, faultCallbackCount);

        async Task VerifyAsync(Func<Func<CancellationToken, Task>, Action<AsyncTransientOperationOptions>, Task> runner)
        {
            using (var cts = new CancellationTokenSource())
            {
                var invocations = 0;
                var detectionStrategyCalls = 0;
                var expectedException = new OperationCanceledException("caller-canceled", cts.Token);

                var task = runner(async ct =>
                {
                    await Task.Yield();
                    invocations++;
                    cts.Cancel();
                    throw expectedException;
                }, o =>
                {
                    o.EnableRecovery = enableRecovery;
                    o.CancellationToken = cts.Token;
                    o.RetryAttempts = 2;
                    o.RetryStrategy = _ => TimeSpan.FromMinutes(5);
                    o.DetectionStrategy = _ =>
                    {
                        detectionStrategyCalls++;
                        return isTransientFault;
                    };
                });

                var ex = await Assert.ThrowsAsync<OperationCanceledException>(() => task);
                Assert.Same(expectedException, ex);
                Assert.True(task.IsCanceled);
                Assert.Equal(1, invocations);
                Assert.Equal(0, detectionStrategyCalls);
            }
        }
    }

    [Fact]
    public async Task AsyncOperations_ShouldPropagateOperationCanceledException_WhenLinkedTokenCancelsFromSuppliedToken()
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        await VerifyAsync((body, setup) => TransientOperation.WithActionAsync(body, setup));
        await VerifyAsync((body, setup) => TransientOperation.WithFuncAsync(async ct =>
        {
            await body(ct).ConfigureAwait(false);
            return 7;
        }, setup));

        Assert.Equal(0, faultCallbackCount);

        async Task VerifyAsync(Func<Func<CancellationToken, Task>, Action<AsyncTransientOperationOptions>, Task> runner)
        {
            using (var callerCts = new CancellationTokenSource())
            using (var internalCts = new CancellationTokenSource())
            using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(callerCts.Token, internalCts.Token))
            {
                var invocations = 0;
                var detectionStrategyCalls = 0;

                var task = runner(async ct =>
                {
                    await Task.Yield();
                    invocations++;
                    callerCts.Cancel();
                    linkedCts.Token.ThrowIfCancellationRequested();
                }, o =>
                {
                    o.EnableRecovery = true;
                    o.CancellationToken = callerCts.Token;
                    o.RetryAttempts = 2;
                    o.RetryStrategy = _ => TimeSpan.FromMinutes(5);
                    o.DetectionStrategy = _ =>
                    {
                        detectionStrategyCalls++;
                        return true;
                    };
                });

                var ex = await Assert.ThrowsAsync<OperationCanceledException>(() => task);
                Assert.Equal(linkedCts.Token, ex.CancellationToken);
                Assert.True(task.IsCanceled);
                Assert.Equal(1, invocations);
                Assert.Equal(0, detectionStrategyCalls);
            }
        }
    }

    [Fact]
    public async Task AsyncOperations_ShouldPropagateTaskCanceledException_WhenCanceledDuringRetryDelay()
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        await VerifyAsync((body, setup) => TransientOperation.WithActionAsync(body, setup));
        await VerifyAsync((body, setup) => TransientOperation.WithFuncAsync(async ct =>
        {
            await body(ct).ConfigureAwait(false);
            return 1;
        }, setup));

        Assert.Equal(0, faultCallbackCount);

        async Task VerifyAsync(Func<Func<CancellationToken, Task>, Action<AsyncTransientOperationOptions>, Task> runner)
        {
            using (var cts = new CancellationTokenSource())
            {
                var invocations = 0;
                var enteringDelay = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

                var task = runner(async ct =>
                {
                    await Task.Yield();
                    invocations++;
                    throw new TimeoutException("transient-before-delay");
                }, o =>
                {
                    o.EnableRecovery = true;
                    o.CancellationToken = cts.Token;
                    o.RetryAttempts = 3;
                    o.RetryStrategy = attempt => attempt == 0 ? TimeSpan.Zero : TimeSpan.FromMinutes(5);
                    o.DetectionStrategy = ex =>
                    {
                        if (invocations == 2)
                        {
                            enteringDelay.TrySetResult(true);
                        }
                        return ex is TimeoutException;
                    };
                });

                await enteringDelay.Task;
                Assert.False(task.IsCompleted);

                cts.Cancel();

                await Assert.ThrowsAsync<TaskCanceledException>(() => task);
                Assert.True(task.IsCanceled);
                Assert.Equal(2, invocations);
            }
        }
    }

    [Fact]
    public async Task AsyncOperations_ShouldPropagateTaskCanceledExceptionImmediately_WhenCanceledBeforeTransientFaultEntersDelay()
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        await VerifyAsync((body, setup) => TransientOperation.WithActionAsync(body, setup));
        await VerifyAsync((body, setup) => TransientOperation.WithFuncAsync(async ct =>
        {
            await body(ct).ConfigureAwait(false);
            return 1;
        }, setup));

        Assert.Equal(0, faultCallbackCount);

        async Task VerifyAsync(Func<Func<CancellationToken, Task>, Action<AsyncTransientOperationOptions>, Task> runner)
        {
            using (var cts = new CancellationTokenSource())
            {
                var invocations = 0;

                var task = runner(async ct =>
                {
                    await Task.Yield();
                    invocations++;
                    cts.Cancel();
                    throw new TimeoutException("transient-after-cancel");
                }, o =>
                {
                    o.EnableRecovery = true;
                    o.CancellationToken = cts.Token;
                    o.RetryAttempts = 2;
                    o.RetryStrategy = _ => TimeSpan.FromMinutes(5);
                    o.DetectionStrategy = ex => ex is TimeoutException;
                });

                await Assert.ThrowsAsync<TaskCanceledException>(() => task);
                Assert.True(task.IsCanceled);
                Assert.Equal(1, invocations);
            }
        }
    }

    [Fact]
    public async Task AsyncOperations_ShouldWrapNonTransientExceptionInAggregateException_EvenWhenTokenIsCanceledDuringExecution()
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        await VerifyAsync((body, setup) => TransientOperation.WithActionAsync(body, setup));
        await VerifyAsync((body, setup) => TransientOperation.WithFuncAsync(async ct =>
        {
            await body(ct).ConfigureAwait(false);
            return 1;
        }, setup));

        Assert.Equal(0, faultCallbackCount);

        async Task VerifyAsync(Func<Func<CancellationToken, Task>, Action<AsyncTransientOperationOptions>, Task> runner)
        {
            using (var cts = new CancellationTokenSource())
            {
                var invocations = 0;
                var expectedException = new InvalidOperationException("non-transient-fault");

                var task = runner(async ct =>
                {
                    await Task.Yield();
                    invocations++;
                    cts.Cancel();
                    throw expectedException;
                }, o =>
                {
                    o.EnableRecovery = true;
                    o.CancellationToken = cts.Token;
                    o.RetryAttempts = 2;
                    o.RetryStrategy = _ => TimeSpan.Zero;
                    o.DetectionStrategy = _ => false;
                });

                var aggregate = await Assert.ThrowsAsync<AggregateException>(() => task);
                Assert.True(task.IsFaulted);
                Assert.Equal(1, invocations);
                Assert.Same(expectedException, Assert.Single(aggregate.InnerExceptions));
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AsyncOperations_ShouldTreatUnrelatedCancellationExceptionAsOperationFault_WhenSuppliedTokenIsNotCanceled(bool isTransientFault)
    {
        var faultCallbacks = new List<TransientFaultEvidence>();
        TransientOperation.FaultCallback = evidence => faultCallbacks.Add(evidence);

        await VerifyAsync((body, setup) => TransientOperation.WithActionAsync(body, setup));
        await VerifyAsync((body, setup) => TransientOperation.WithFuncAsync(async ct =>
        {
            await body(ct).ConfigureAwait(false);
            return 1;
        }, setup));

        async Task VerifyAsync(Func<Func<CancellationToken, Task>, Action<AsyncTransientOperationOptions>, Task> runner)
        {
            using (var callerCts = new CancellationTokenSource())
            using (var unrelatedCts = new CancellationTokenSource())
            {
                unrelatedCts.Cancel();
                var invocations = 0;
                faultCallbacks.Clear();

                var task = runner(async ct =>
                {
                    await Task.Yield();
                    invocations++;
                    throw new OperationCanceledException("unrelated-cancellation", unrelatedCts.Token);
                }, o =>
                {
                    o.EnableRecovery = true;
                    o.CancellationToken = callerCts.Token;
                    o.RetryAttempts = 2;
                    o.RetryStrategy = _ => TimeSpan.Zero;
                    o.DetectionStrategy = ex => isTransientFault && ex is OperationCanceledException;
                });

                var aggregate = await Assert.ThrowsAsync<AggregateException>(() => task);
                Assert.True(task.IsFaulted);
                Assert.False(task.IsCanceled);

                if (isTransientFault)
                {
                    Assert.Equal(3, invocations);
                    Assert.Equal(4, aggregate.InnerExceptions.Count);
                    Assert.IsType<TransientFaultException>(aggregate.InnerExceptions[0]);
                    Assert.All(aggregate.InnerExceptions.Skip(1), inner => Assert.IsType<OperationCanceledException>(inner));
                    Assert.Single(faultCallbacks);
                }
                else
                {
                    Assert.Equal(1, invocations);
                    var inner = Assert.IsType<OperationCanceledException>(Assert.Single(aggregate.InnerExceptions));
                    Assert.Equal(unrelatedCts.Token, inner.CancellationToken);
                    Assert.Empty(faultCallbacks);
                }
            }
        }
    }

    [Fact]
    public async Task AsyncOperations_ShouldRetryAndRecoverFromUnrelatedTaskCanceledException_WhenDetectedAsTransient()
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        var actionInvocations = 0;
        await TransientOperation.WithActionAsync(async ct =>
        {
            await Task.Yield();
            actionInvocations++;
            if (actionInvocations < 3) { throw new TaskCanceledException("simulated-http-timeout"); }
        }, o =>
        {
            o.EnableRecovery = true;
            o.RetryAttempts = 2;
            o.RetryStrategy = _ => TimeSpan.Zero;
            o.DetectionStrategy = ex => ex is TaskCanceledException;
        });

        var funcInvocations = 0;
        var result = await TransientOperation.WithFuncAsync(async ct =>
        {
            await Task.Yield();
            funcInvocations++;
            if (funcInvocations < 3) { throw new TaskCanceledException("simulated-http-timeout"); }
            return "recovered-from-timeout";
        }, o =>
        {
            o.EnableRecovery = true;
            o.RetryAttempts = 2;
            o.RetryStrategy = _ => TimeSpan.Zero;
            o.DetectionStrategy = ex => ex is TaskCanceledException;
        });

        Assert.Equal(3, actionInvocations);
        Assert.Equal(3, funcInvocations);
        Assert.Equal("recovered-from-timeout", result);
        Assert.Equal(0, faultCallbackCount);
    }

    [Fact]
    public async Task AsyncOperations_ShouldPropagateUnrelatedCancellationExceptionDirectly_WhenRecoveryIsDisabled()
    {
        var faultCallbackCount = 0;
        TransientOperation.FaultCallback = _ => faultCallbackCount++;

        using (var callerCts = new CancellationTokenSource())
        {
            var actionInvocations = 0;
            var expectedActionEx = new TaskCanceledException("unrelated-action-timeout");
            var caughtAction = await Assert.ThrowsAsync<TaskCanceledException>(() => TransientOperation.WithActionAsync(async ct =>
            {
                await Task.Yield();
                actionInvocations++;
                throw expectedActionEx;
            }, o =>
            {
                o.EnableRecovery = false;
                o.CancellationToken = callerCts.Token;
                o.RetryAttempts = 2;
                o.RetryStrategy = _ => TimeSpan.Zero;
                o.DetectionStrategy = _ => true;
            }));
            Assert.Same(expectedActionEx, caughtAction);
            Assert.Equal(1, actionInvocations);

            var funcInvocations = 0;
            var expectedFuncEx = new TaskCanceledException("unrelated-func-timeout");
            var caughtFunc = await Assert.ThrowsAsync<TaskCanceledException>(() => TransientOperation.WithFuncAsync<int>(async ct =>
            {
                await Task.Yield();
                funcInvocations++;
                throw expectedFuncEx;
            }, o =>
            {
                o.EnableRecovery = false;
                o.CancellationToken = callerCts.Token;
                o.RetryAttempts = 2;
                o.RetryStrategy = _ => TimeSpan.Zero;
                o.DetectionStrategy = _ => true;
            }));
            Assert.Same(expectedFuncEx, caughtFunc);
            Assert.Equal(1, funcInvocations);
        }

        Assert.Equal(0, faultCallbackCount);
    }

    [Fact]
    public async Task Operations_ShouldDistinguishZeroRetryAttemptsFromDisabledRecovery_WhenRecoveryIsEnabled()
    {
        var faultCallbacks = new List<TransientFaultEvidence>();
        TransientOperation.FaultCallback = evidence => faultCallbacks.Add(evidence);

        void Setup(TransientOperationOptions options)
        {
            options.EnableRecovery = true;
            options.RetryAttempts = 0;
            options.RetryStrategy = _ => TimeSpan.Zero;
            options.DetectionStrategy = ex => ex is TimeoutException;
        }

        var actionInvocations = 0;
        var actionEx = new TimeoutException("zero-retry-action");
        var actionAgg = Assert.Throws<AggregateException>(() => TransientOperation.WithAction(() =>
        {
            actionInvocations++;
            throw actionEx;
        }, Setup));
        Assert.Equal(1, actionInvocations);
        Assert.Equal(2, actionAgg.InnerExceptions.Count);
        Assert.Equal(0, Assert.IsType<TransientFaultException>(actionAgg.InnerExceptions[0]).Evidence.Attempts);
        Assert.Same(actionEx, actionAgg.InnerExceptions[1]);
        Assert.Single(faultCallbacks);
        faultCallbacks.Clear();

        var funcInvocations = 0;
        var funcEx = new TimeoutException("zero-retry-func");
        var funcAgg = Assert.Throws<AggregateException>(() => TransientOperation.WithFunc<int>(() =>
        {
            funcInvocations++;
            throw funcEx;
        }, Setup));
        Assert.Equal(1, funcInvocations);
        Assert.Equal(2, funcAgg.InnerExceptions.Count);
        Assert.Equal(0, Assert.IsType<TransientFaultException>(funcAgg.InnerExceptions[0]).Evidence.Attempts);
        Assert.Same(funcEx, funcAgg.InnerExceptions[1]);
        Assert.Single(faultCallbacks);
        faultCallbacks.Clear();

        var asyncActionInvocations = 0;
        var asyncActionEx = new TimeoutException("zero-retry-async-action");
        var asyncActionAgg = await Assert.ThrowsAsync<AggregateException>(() => TransientOperation.WithActionAsync(_ =>
        {
            asyncActionInvocations++;
            throw asyncActionEx;
        }, Setup));
        Assert.Equal(1, asyncActionInvocations);
        Assert.Equal(2, asyncActionAgg.InnerExceptions.Count);
        Assert.Equal(0, Assert.IsType<TransientFaultException>(asyncActionAgg.InnerExceptions[0]).Evidence.Attempts);
        Assert.Same(asyncActionEx, asyncActionAgg.InnerExceptions[1]);
        Assert.Single(faultCallbacks);
        faultCallbacks.Clear();

        var asyncFuncInvocations = 0;
        var asyncFuncEx = new TimeoutException("zero-retry-async-func");
        var asyncFuncAgg = await Assert.ThrowsAsync<AggregateException>(() => TransientOperation.WithFuncAsync<int>(_ =>
        {
            asyncFuncInvocations++;
            throw asyncFuncEx;
        }, Setup));
        Assert.Equal(1, asyncFuncInvocations);
        Assert.Equal(2, asyncFuncAgg.InnerExceptions.Count);
        Assert.Equal(0, Assert.IsType<TransientFaultException>(asyncFuncAgg.InnerExceptions[0]).Evidence.Attempts);
        Assert.Same(asyncFuncEx, asyncFuncAgg.InnerExceptions[1]);
        Assert.Single(faultCallbacks);
    }
}
