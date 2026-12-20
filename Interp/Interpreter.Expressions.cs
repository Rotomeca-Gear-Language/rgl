using Rgl.IR;
using Rgl.IR.Expressions;
using Rgl.IR.Symbols;
using Rgl.IR.Types;
using Rgl.Text;

namespace Rgl.Interp;

internal sealed partial class Interpreter
{
    private object? _Evaluate(IrExpression expression)
    {
        switch (expression)
        {
            case IrIntegerConstant integer:
                return (Int128)integer.Value;
            case IrFloatConstant number:
                return number.Value;
            case IrBoolConstant flag:
                return flag.Value;
            case IrStringConstant text:
                return text.Value;
            case IrNullConstant:
                return null;
            case IrVariableReference variable:
                return _Load(variable.Variable, variable.Span);
            case IrParameterReference parameter:
                return _Load(parameter.Parameter, parameter.Span);
            case IrMove move:
            {
                var moved = _Load(move.Source.Variable, move.Span);
                _frame.Slots.Remove(move.Source.Variable);
                return moved;
            }
            case IrPipelineValue:
                return _pipeline;
            case IrSwitchValue switchValue:
                return _frame.Switches[switchValue.SwitchId];
            case IrTemplate template:
                return string.Concat(template.Parts.Select(part => Composite.TypedText(_Evaluate(part), part.Type, false)));
            case IrRead:
                return _input.ReadLine() ?? "";
            case IrUnary unary:
                return _Unary(unary);
            case IrBinary binary:
                return _Binary(binary);
            case IrConversion conversion:
                return _Convert(conversion);
            case IrNumericCast cast:
                return _NumericCast(cast);
            case IrRetype retype:
                // La même valeur sous un autre type RGL (marque d'ingot, borne vue comme sa base) : rien ne change à l'exécution.
                return _Evaluate(retype.Value);
            case IrConditional conditional:
                return _Evaluate((bool)_Evaluate(conditional.Condition)! ? conditional.WhenTrue : conditional.WhenFalse);
            case IrIncrement increment:
                return _Increment(increment);
            case IrCall call:
                return _Call(call);
            case IrPoolValue pool:
                return _Evaluate(pool.Value);
            case IrLambda lambda:
                return _MakeLambda(lambda);
            case IrGearReference reference:
                return new RglFunction(null, null, reference.Gear);
            case IrInvoke invoke:
                return _Invoke(invoke);
            case IrEach each:
                return _Each(each);
            case IrStepInput:
                return _stepInput;
            case IrElementValue:
                return _element;
            case IrIndexValue:
                return (Int128)_elementIndex;
            case IrAccumulatorValue:
                return _accumulator;
            default:
                if (_TryEvaluateCollection(expression, out var collected)) return collected;
                if (_TryEvaluateUnion(expression, out var united)) return united;
                if (_TryEvaluateCast(expression, out var converted)) return converted;
                if (_TryEvaluateTemporal(expression, out var temporal)) return temporal;
                if (_TryEvaluateRegex(expression, out var regex)) return regex;
                if (_TryEvaluateAsync(expression, out var asynchronous)) return asynchronous;
                if (_TryEvaluateAsyncIo(expression, out var asyncIo)) return asyncIo;
                if (_TryEvaluateFiles(expression, out var filed)) return filed;
                if (_TryEvaluateJson(expression, out var json)) return json;
                if (_TryEvaluateXml(expression, out var xml)) return xml;
                if (_TryEvaluateMisc(expression, out var misc)) return misc;
                throw new InterpreterUnsupportedException(expression.Span, _Describe(expression));
        }
    }

    private object? _Load(object symbol, SourceSpan span)
    {
        if (_Find(symbol) is { } frame) return frame.Slots[symbol];
        throw new ProgramStopException("variable lue avant d'avoir une valeur", span);
    }

    private void _Store(VariableSymbol variable, object? value)
    {
        (_Find(variable) ?? _frame).Slots[variable] = value;
    }

    // ---------------------------------------------------------------- opérateurs

    private object? _Unary(IrUnary unary)
    {
        var operand = _Evaluate(unary.Operand);
        switch (unary.Operator)
        {
            case IrUnaryOperator.Not:
                return !(bool)operand!;
            case IrUnaryOperator.Negate when operand is RglDuration duration:
                if (duration.Milliseconds == long.MinValue) throw new ProgramStopException("débordement de durée");
                return new RglDuration(-duration.Milliseconds);
            case IrUnaryOperator.Negate when operand is double number:
                return _RoundTo(-number, unary.Type);
            case IrUnaryOperator.Negate:
                return _Integer(-(Int128)operand!, unary.Type, unary.Span);
            default:
                return Values.Wrap(~(Int128)operand!, _IntegerKind(unary.Type, unary.Span));
        }
    }

    private object? _Binary(IrBinary binary)
    {
        // and et or n'évaluent leur droite que si la gauche ne décide pas.
        if (binary.Operator == IrBinaryOperator.And) return (bool)_Evaluate(binary.Left)! && (bool)_Evaluate(binary.Right)!;
        if (binary.Operator == IrBinaryOperator.Or) return (bool)_Evaluate(binary.Left)! || (bool)_Evaluate(binary.Right)!;

        var left = _Evaluate(binary.Left);
        var right = _Evaluate(binary.Right);
        switch (binary.Operator)
        {
            case IrBinaryOperator.Concatenate:
                return (string)left! + (string)right!;
            case IrBinaryOperator.Equal:
                return _Equal(left, right);
            case IrBinaryOperator.Less:
                return _Compare(left, right) < 0;
            case IrBinaryOperator.Greater:
                return _Compare(left, right) > 0;
            case IrBinaryOperator.LessOrEqual:
                return _Compare(left, right) <= 0;
            case IrBinaryOperator.GreaterOrEqual:
                return _Compare(left, right) >= 0;
            case IrBinaryOperator.Xor:
                return (bool)left! ^ (bool)right!;
        }

        if (left is RglDuration or RglDateTime || right is RglDuration or RglDateTime)
            return _Temporal(binary, left, right);
        if (left is double || right is double)
            return _Floating(binary, _ToDouble(left), _ToDouble(right));
        return _Integers(binary, (Int128)left!, (Int128)right!);
    }

    private object? _Floating(IrBinary binary, double left, double right) => binary.Operator switch
    {
        IrBinaryOperator.Add => _RoundTo(left + right, binary.Type),
        IrBinaryOperator.Subtract => _RoundTo(left - right, binary.Type),
        IrBinaryOperator.Multiply => _RoundTo(left * right, binary.Type),
        IrBinaryOperator.Divide => _RoundTo(left / right, binary.Type),
        _ => throw new InterpreterUnsupportedException(binary.Span, $"l'opérateur {binary.Operator} sur des flottants"),
    };

    private object? _Integers(IrBinary binary, Int128 left, Int128 right)
    {
        var kind = _IntegerKind(binary.Type, binary.Span);
        switch (binary.Operator)
        {
            case IrBinaryOperator.Add:
                return _Integer(left + right, binary.Type, binary.OperatorSpan);
            case IrBinaryOperator.Subtract:
                return _Integer(left - right, binary.Type, binary.OperatorSpan);
            case IrBinaryOperator.Multiply:
                return _Integer(left * right, binary.Type, binary.OperatorSpan);
            case IrBinaryOperator.Divide:
                if (right == 0) throw _Fail("division entière par zéro", binary.OperatorSpan);
                return _Integer(left / right, binary.Type, binary.OperatorSpan);
            case IrBinaryOperator.Remainder:
                if (right == 0) throw _Fail("division entière par zéro", binary.OperatorSpan);
                return left % right;
            case IrBinaryOperator.BitAnd:
                return Values.Wrap(left & right, kind);
            case IrBinaryOperator.BitOr:
                return Values.Wrap(left | right, kind);
            case IrBinaryOperator.BitXor:
                return Values.Wrap(left ^ right, kind);
            case IrBinaryOperator.ShiftLeft:
            case IrBinaryOperator.ShiftRight:
            {
                var bits = Values.Bits(kind);
                if (right < 0 || right >= bits)
                {
                    if (_overflow == OverflowMode.Checked) throw new ProgramStopException("décalage hors limites", binary.OperatorSpan);
                    right &= bits - 1;
                }
                var count = (int)right;
                return binary.Operator == IrBinaryOperator.ShiftLeft ? Values.Wrap(left << count, kind) : left >> count;
            }
            default:
                throw new InterpreterUnsupportedException(binary.Span, $"l'opérateur {binary.Operator}");
        }
    }

    /// <summary>Le résultat d'une opération entière : arrêt si elle déborde en mode <c>checked</c>, sinon réduit modulo 2^n.</summary>
    private object _Integer(Int128 value, IrType type, SourceSpan span)
    {
        var kind = _IntegerKind(type, span);
        if (Values.Fits(value, kind)) return value;
        if (_overflow == OverflowMode.Checked) throw new ProgramStopException("débordement d'entier", span);
        return Values.Wrap(value, kind);
    }

    private static PrimitiveKind _IntegerKind(IrType type, SourceSpan span) =>
        type is PrimitiveType { IsInteger: true } primitive
            ? primitive.Kind
            : throw new InterpreterUnsupportedException(span, $"un calcul sur le type {type}");

    private static double _RoundTo(double value, IrType type) =>
        type is PrimitiveType { Kind: PrimitiveKind.Float } ? (float)value : value;

    private static double _ToDouble(object? value) => value is Int128 integer ? (double)integer : (double)value!;

    private static bool _Equal(object? left, object? right) => Composite.Equal(left, right);

    private static int _Compare(object? left, object? right) => (left, right) switch
    {
        (RglDuration a, RglDuration b) => a.Milliseconds.CompareTo(b.Milliseconds),
        (RglDateTime a, RglDateTime b) => a.Milliseconds.CompareTo(b.Milliseconds),
        (Int128 a, Int128 b) => a.CompareTo(b),
        (string a, string b) => string.CompareOrdinal(a, b),
        _ => _ToDouble(left).CompareTo(_ToDouble(right)),
    };

    // ---------------------------------------------------------------- conversions

    /// <summary>Une conversion que le binder a jugée sans perte : un entier s'élargit, un flottant se précise.</summary>
    private object? _Convert(IrConversion conversion)
    {
        var value = _Evaluate(conversion.Operand);
        switch (conversion.Type)
        {
            case PrimitiveType { Kind: PrimitiveKind.Float or PrimitiveKind.Double } target when value is Int128 or double:
                return _RoundTo(_ToDouble(value), target);
            case PrimitiveType { IsInteger: true } when value is Int128:
            case PrimitiveType { Kind: PrimitiveKind.Bool or PrimitiveKind.String }:
            case NullableType:
                return value;
            default:
                throw new InterpreterUnsupportedException(conversion.Span, $"la conversion vers {conversion.Type}");
        }
    }

    /// <summary>
    /// Un <c>as</c> entre nombres : un entier qui ne tient pas arrête le programme quand le cast est contrôlé, sinon se réduit modulo 2^n ;
    /// un flottant se tronque vers zéro et arrête toujours le programme s'il sort de l'intervalle ou vaut NaN.
    /// </summary>
    private object? _NumericCast(IrNumericCast cast)
    {
        var value = _Evaluate(cast.Value);
        var target = cast.Target;
        if (target.Kind is PrimitiveKind.Float or PrimitiveKind.Double)
            return _RoundTo(_ToDouble(value), target);
        if (!target.IsInteger)
            throw new InterpreterUnsupportedException(cast.Span, $"le cast vers {target}");

        if (value is double number)
        {
            if (double.IsNaN(number) || number <= -9.3e18 && target.Kind != PrimitiveKind.Long || Math.Abs(number) >= 1.9e19)
                throw _Fail($"conversion impossible : la valeur ne tient pas dans un {target}", cast.Span, cast: true);
            var truncated = (Int128)Math.Truncate(number);
            if (!Values.Fits(truncated, target.Kind))
                throw _Fail($"conversion impossible : la valeur ne tient pas dans un {target}", cast.Span, cast: true);
            return truncated;
        }

        var integer = (Int128)value!;
        if (Values.Fits(integer, target.Kind)) return integer;
        if (cast.Checked) throw _Fail($"conversion impossible : la valeur ne tient pas dans un {target}", cast.Span, cast: true);
        return Values.Wrap(integer, target.Kind);
    }

    private object? _Increment(IrIncrement increment)
    {
        var old = _Load(increment.Variable, increment.Span);
        var step = increment.IsDecrement ? -increment.Step : increment.Step;
        object updated = old is double number
            ? _RoundTo(number + step, increment.Type)
            : _Integer((Int128)old! + step, increment.Type, increment.Span);
        if (increment.Type is PrimitiveType { Bounds: { } bounds } bounded && !_InBounds(bounds, updated))
            throw _Fail($"valeur hors des bornes de {bounded}", increment.Span, cast: true);
        _Store(increment.Variable, updated);
        return increment.IsPost ? old : updated;
    }

    // ---------------------------------------------------------------- appels

    /// <summary>
    /// L'appel d'un gear. Pour un guard : la valeur, ou l'échec de l'appelant avec la même erreur ; <paramref name="raw"/> rend le
    /// <see cref="RglGuarded"/> tel quel (étape de train), et un appel qui rend un résultat (<c>AsResult</c>) le met en <c>ok</c> ou <c>err</c>.
    /// </summary>
    private object? _Call(IrCall call, bool raw = false)
    {
        var symbol = call.Gear;
        if (symbol.IsNative && Intrinsics.Find(symbol) is { } intrinsic)
        {
            // Un bloc C++ de la std qui a son équivalent C# : les arguments évalués comme pour un appel ordinaire, puis l'équivalent.
            var values = call.Arguments.Select(_Stored).ToArray();
            return intrinsic(new IntrinsicContext(_input, _error, _arguments), values);
        }
        if (symbol.IsNative)
            throw new InterpreterUnsupportedException(call.Span, symbol.InlineCpp is { } block
                ? $"le bloc C++ de {Path.GetFileName(block.Source.Path)}:{block.StartPosition.Line}"
                : $"l'appel de « {symbol.Name} »");

        // Les arguments s'évaluent de gauche à droite chez l'appelant ; un défaut omis s'évalue chez l'appelé.
        var arguments = new object?[call.Arguments.Count];
        for (var i = 0; i < arguments.Length; i++)
            if (call.Arguments[i] is not IrOmittedArgument) arguments[i] = symbol.Parameters[i].IsMutable ? _Evaluate(call.Arguments[i]) : _Stored(call.Arguments[i]);

        if (symbol.Async is AsyncMode.Async or AsyncMode.Fire or AsyncMode.Task)
            return _Spawn(symbol, arguments, call.Arguments.Select(a => a is IrOmittedArgument).ToArray(), call.Span, startNow: symbol.Async != AsyncMode.Task);

        var finals = symbol.Parameters.Any(p => p.IsMutable) ? new object?[arguments.Length] : null;
        var result = _RunGear(symbol, arguments, call.Arguments.Select(a => a is IrOmittedArgument).ToArray(), call.Span, finals);
        if (finals is not null)
        {
            // Un paramètre mut modifie la variable de l'appelant : son contenu l'est déjà (même objet), sa valeur entière est reprise au retour.
            for (var i = 0; i < finals.Length; i++)
            {
                if (!symbol.Parameters[i].IsMutable) continue;
                switch (call.Arguments[i])
                {
                    case IrVariableReference variable:
                        _Store(variable.Variable, finals[i]);
                        break;
                    case IrParameterReference parameter when _Find(parameter.Parameter) is { } owner:
                        owner.Slots[parameter.Parameter] = finals[i];
                        break;
                    case IrElementValue:
                        _mutOut = finals[i];
                        break;
                }
            }
        }
        if (result is not RglGuarded guarded || raw) return result;
        if (call.AsResult) return new RglResult(!guarded.Failed, guarded.Failed ? guarded.Error : guarded.Value);
        if (guarded.Failed) throw new GuardFailureException(guarded.Error);
        return guarded.Value;
    }

    /// <summary>Exécute un gear : un nouveau frame, ses paramètres liés, son corps ; les paramètres omis prennent leur valeur par défaut.</summary>
    private object? _RunGear(GearSymbol symbol, object?[] arguments, bool[]? omitted, SourceSpan span, object?[]? finals = null)
    {
        if (!_gears.TryGetValue(symbol, out var gear))
            throw new InterpreterUnsupportedException(span, $"l'appel de « {symbol.Name} » (gear sans corps)");
        var limit = _program.RecursionLimit;
        var isTail = _tailGears.Contains(symbol);
        var counted = symbol.IsRecursive && limit is not null && !isTail;
        if (counted && _recursionDepth >= limit)
            throw new ProgramStopException($"récursion trop profonde, plus de {limit} appels imbriqués", symbol.Declaration);
        if (counted) _recursionDepth++;
        try
        {

        var isGuard = symbol.Kind == GearKind.Guard;
        return _RunBody(gear.Overflow ?? _program.Overflow, null, isGuard, () =>
        {
            for (var i = 0; i < arguments.Length; i++)
            {
                var parameter = symbol.Parameters[i];
                _frame.Slots[parameter] = omitted is not null && omitted[i]
                    ? _Evaluate(gear.Defaults!.First(d => d.Parameter == parameter).Value)
                    : arguments[i];
            }
            var taps = gear.Taps ?? [];
            foreach (var tap in taps.Where(t => !t.IsAfter)) _RunTap(tap, symbol.Parameters.Count > 0 ? _frame.Slots[symbol.Parameters[0]] : null);

            object? outcome;
            if (isGuard)
            {
                outcome = _GuardBody(symbol, gear);
            }
            else
            {
                var enclosing = _gear;
                _gear = isTail ? symbol : null;
                try
                {
                    var flow = _ExecuteBlock(gear.Body);
                    // Un appel terminal à soi-même : les paramètres reçoivent les nouveaux arguments et le corps recommence, sans nouvelle pile.
                    while (flow.Kind == FlowKind.Return && flow.Value is TailCallRequest tail)
                    {
                        for (var i = 0; i < tail.Arguments.Length; i++) _frame.Slots[symbol.Parameters[i]] = tail.Arguments[i];
                        flow = _ExecuteBlock(gear.Body);
                    }
                    outcome = flow.Kind == FlowKind.Return ? flow.Value : null;
                }
                finally
                {
                    _gear = enclosing;
                }
            }
            // Un guard qui a échoué n'exécute pas ses taps « after » ; ils ne changent jamais la valeur rendue.
            if (outcome is not RglGuarded { Failed: true })
                foreach (var tap in taps.Where(t => t.IsAfter)) _RunTap(tap, outcome is RglGuarded guardedOutcome ? guardedOutcome.Value : outcome);
            if (finals is not null)
                for (var i = 0; i < finals.Length; i++)
                    if (symbol.Parameters[i].IsMutable) finals[i] = _frame.Slots[symbol.Parameters[i]];
            return outcome;
        }, symbol.Name);
        }
        finally
        {
            if (counted) _recursionDepth--;
        }
    }

    /// <summary>Exécute <paramref name="body"/> dans un frame neuf (fils de <paramref name="parent"/>), puis rétablit l'état de l'appelant.</summary>
    private object? _RunBody(OverflowMode overflow, Frame? parent, bool inGuard, Func<object?> body, string name = "")
    {
        var callerFrame = _frame;
        var callerOverflow = _overflow;
        var callerPipeline = _pipeline;
        var callerInGuard = _inGuard;
        var callerFinished = _finished;
        _frame = new Frame { Parent = parent };
        _overflow = overflow;
        _inGuard = inGuard;
        _finished = false;
        _depth++;
        if (_debugger is not null) _callStack.Add(_NewDebugFrame(name, _frame));
        try
        {
            return body();
        }
        finally
        {
            if (_debugger is not null) _callStack.RemoveAt(_callStack.Count - 1);
            _depth--;
            _frame = callerFrame;
            _overflow = callerOverflow;
            _pipeline = callerPipeline;
            _inGuard = callerInGuard;
            _finished = callerFinished;
        }
    }
}
