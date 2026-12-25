using System;

namespace Cuemon.Threading;
internal sealed class ForLoopIterator<TOperand> : ForwardIterator<TOperand> where TOperand : struct, IComparable<TOperand>, IEquatable<TOperand>, IConvertible
{
    private bool _initialized;

    internal ForLoopIterator(ForLoopRuleset<TOperand> rules)
    {
        Rules = rules;
    }

    private ForLoopRuleset<TOperand> Rules { get; }

    public override bool Read()
    {
        Current = _initialized ? Rules.Iterator(Current, Rules.Assignment, Rules.Step) : Rules.From;
        _initialized = true;
        return Rules.Condition(Current, Rules.Relation, Rules.To);
    }
}
