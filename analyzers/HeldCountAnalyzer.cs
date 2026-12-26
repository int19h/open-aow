using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Aow.Analyzers;

/// <summary>
/// AOW0006: a method that raises a count and lowers the same count lowers it in a <c>finally</c>, or holds it in a
/// <c>using</c> scope, and no call stands between the raise and that block (issue 623). A raise by hand and the
/// paired method count as the same count. A raise in one branch of an if with an unconditional lower in a following
/// finally is reported too. A throw between the two otherwise leaves the count raised for the rest of the game. The
/// holder of a count is kept, because a dropped one leaves the count raised as well.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HeldCountAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "AOW0006";

    // The words that start or end the name of a member that raises a count, with the words of its counterpart.
    private static readonly ImmutableArray<(string Raise, string Lower)> s_pairs = [("Lock", "Unlock"), ("Begin", "End"), ("Disable", "Enable")];

    public static DiagnosticDescriptor Rule { get; } = new(
        id: DiagnosticId,
        title: "A raised count is given back in a finally block or by a holder",
        messageFormat: "'{0}' raises a count that '{1}' lowers in the same method, and a call in between can throw: hold it in a using scope (HeldLock) or lower it in the finally block of a try that starts right after the raise",
        category: "Reliability",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A throw between the raise and the lower of a count leaves the count raised. The method holds the count in a using scope or lowers it in a finally block (issue 623).");

    public static DiagnosticDescriptor DroppedRule { get; } = new(
        id: DiagnosticId,
        title: "A raised count is given back in a finally block or by a holder",
        messageFormat: "'{0}' gives the holder of a raised count and nothing keeps it: hold it in a using scope, return it or store it, or call KeepRaised on it when the count stays raised (HeldLock)",
        category: "Reliability",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "The holder of a count is the way to lower it. A dropped holder leaves the count raised (issue 623).");

    public static DiagnosticDescriptor BranchRule { get; } = new(
        id: DiagnosticId,
        title: "A raised count is given back in a finally block or by a holder",
        messageFormat: "'{0}' raises a count inside a branch and '{1}' lowers it in a finally that also runs when that branch did not",
        category: "Reliability",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A raise inside one branch of an if with an unconditional lower in a following finally lowers the count on the way that did not raise it (issue 623).");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule, DroppedRule, BranchRule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationBlockAction(static blockContext =>
        {
            foreach (IBlockOperation block in blockContext.OperationBlocks.OfType<IBlockOperation>())
            {
                AnalyzeBody(blockContext, body: block);
            }
        });
    }

    private static void AnalyzeBody(OperationBlockAnalysisContext context, IBlockOperation body)
    {
        Dictionary<SyntaxNode, CountChange> changes = [];
        Dictionary<ISymbol, string?> fieldKeys = [with(SymbolEqualityComparer.Default)];
        List<CountChange> dropped = [];
        foreach (IOperation operation in body.Descendants())
        {
            CountChange? change = Change(operation, compilation: context.Compilation, fieldKeys: fieldKeys);
            if (change is not null)
            {
                changes[operation.Syntax] = change;
            }

            if (HolderUse.Of(operation, isRaise: change is { IsRaise: true }, body: body) is not { } use)
            {
                continue;
            }

            if (use.IsKept)
            {
                // The holder has its owner, so the raise needs no lower in this body.
                _ = changes.Remove(operation.Syntax);
                continue;
            }

            CountChange raise = (change ?? new CountChange(Key: null, Name: Name(operation), IsRaise: true, Operation: operation)) with { Holder = use.Local };
            changes[operation.Syntax] = raise;
            foreach (IOperation release in use.Releases)
            {
                changes[release.Syntax] = new CountChange(Key: null, Name: "Dispose", IsRaise: false, Operation: release) { Holder = use.Local };
            }

            if (use.Releases.IsEmpty)
            {
                dropped.Add(raise);
            }
        }

        if (!changes.Values.Any(static change => change.IsRaise))
        {
            return;
        }

        foreach (CountChange raise in dropped.Where(raise => !changes.Values.Any(change => !change.IsRaise && raise.IsLoweredBy(change) && raise.IsInFunctionOf(change))))
        {
            context.ReportDiagnostic(Diagnostic.Create(DroppedRule, location: raise.Operation.Syntax.GetLocation(), raise.Name));
        }

        HashSet<SyntaxNode> reported = [];
        foreach ((CountChange raise, CountChange lower) in HeldCountFlow.FindOpenRaises(context.GetControlFlowGraph(body), changes: changes))
        {
            _ = reported.Add(raise.Operation.Syntax);
            context.ReportDiagnostic(Diagnostic.Create(Rule, location: raise.Operation.Syntax.GetLocation(), raise.Name, lower.Name));
        }

        ReportBranchRaises(context, body: body, changes: changes, reported: reported);
    }

    private static string Name(IOperation operation) => operation switch
    {
        IInvocationOperation invocation => invocation.TargetMethod.Name,
        IObjectCreationOperation { Type: { } type } => type.Name,
        _ => operation.Syntax.ToString(),
    };

    private static CountChange? Change(IOperation operation, Compilation compilation, Dictionary<ISymbol, string?> fieldKeys) => operation switch
    {
        IIncrementOrDecrementOperation step when Member(step.Target) is { } member => OfMember(operation, member: member, isRaise: step.Kind == OperationKind.Increment),
        ICompoundAssignmentOperation { OperatorKind: BinaryOperatorKind.Add or BinaryOperatorKind.Subtract } assignment when IsOne(assignment.Value) && Member(assignment.Target) is { } member
            => OfMember(operation, member: member, isRaise: assignment.OperatorKind == BinaryOperatorKind.Add),
        ISimpleAssignmentOperation assignment when Member(assignment.Target) is { } member && StepOf(assignment.Value, member: member) is { } isRaise
            => OfMember(operation, member: member, isRaise: isRaise),
        IInvocationOperation { TargetMethod: { Parameters.IsEmpty: true } method } => OfMethod(operation, method: method, compilation: compilation, fieldKeys: fieldKeys),
        _ => null,
    };

    private static CountChange OfMember(IOperation operation, ISymbol member, bool isRaise)
        => new(member.ToDisplayString(), Name: member.Name, IsRaise: isRaise, Operation: operation);

    // The counterpart is a member of the same type or of a base of it. SynchronizeBegin and SynchronizeEnd carry
    // the word at the end of the name, LockBusy and UnlockBusy at the start.
    private static CountChange? OfMethod(IOperation operation, IMethodSymbol method, Compilation compilation, Dictionary<ISymbol, string?> fieldKeys)
    {
        foreach ((string raise, string lower) in s_pairs)
        {
            foreach ((string word, string counterpart, bool isRaise) in new[] { (raise, lower, true), (lower, raise, false) })
            {
                if (Counterpart(method.Name, word: word, counterpart: counterpart) is { } name && HasMember(method.ContainingType, name: name))
                {
                    string raiseName = isRaise ? method.Name : name;
                    return new CountChange($"{method.ContainingType.OriginalDefinition.ToDisplayString()}.{raiseName}", Name: method.Name, IsRaise: isRaise, Operation: operation)
                    {
                        FieldKey = FieldKey(method, compilation: compilation, fieldKeys: fieldKeys),
                    };
                }
            }
        }

        return null;
    }

    // The one count field the method changes in its own body. Two fields, or a call onward, are not tied.
    private static string? FieldKey(IMethodSymbol method, Compilation compilation, Dictionary<ISymbol, string?> fieldKeys)
    {
        IMethodSymbol definition = method.OriginalDefinition;
        if (fieldKeys.TryGetValue(definition, out string? cached))
        {
            return cached;
        }

        string? key = ReadFieldKey(definition, compilation: compilation);
        fieldKeys[definition] = key;
        return key;
    }

    private static string? ReadFieldKey(IMethodSymbol method, Compilation compilation)
    {
        if (method.DeclaringSyntaxReferences is not [var reference] || reference.GetSyntax() is not MethodDeclarationSyntax syntax || !compilation.ContainsSyntaxTree(syntax.SyntaxTree))
        {
            return null;
        }

        SemanticModel model = compilation.GetSemanticModel(syntax.SyntaxTree);
        SyntaxNode? body = (SyntaxNode?)syntax.Body ?? syntax.ExpressionBody;
        IOperation? operation = body is null ? null : model.GetOperation(body) ?? (body is ArrowExpressionClauseSyntax arrow ? model.GetOperation(arrow.Expression) : null);
        if (operation is null)
        {
            return null;
        }

        string? key = null;
        foreach (IOperation step in operation.DescendantsAndSelf())
        {
            if (FieldChangeKey(step) is not string found)
            {
                continue;
            }

            if (key is not null && key != found)
            {
                return null;
            }

            key = found;
        }

        return key;
    }

    private static string? FieldChangeKey(IOperation operation)
    {
        ISymbol? member = operation switch
        {
            IIncrementOrDecrementOperation step => Member(step.Target),
            ICompoundAssignmentOperation { OperatorKind: BinaryOperatorKind.Add or BinaryOperatorKind.Subtract } assignment when IsOne(assignment.Value) => Member(assignment.Target),
            ISimpleAssignmentOperation assignment when Member(assignment.Target) is { } target && StepOf(assignment.Value, member: target) is not null => target,
            _ => null,
        };
        return member?.ToDisplayString();
    }

    private static string? Counterpart(string name, string word, string counterpart)
        => name.StartsWith(word, comparisonType: StringComparison.Ordinal) && (name.Length == word.Length || char.IsUpper(name[word.Length])) ? counterpart + name[word.Length..]
        : name.EndsWith(word, comparisonType: StringComparison.Ordinal) ? name[..^word.Length] + counterpart
        : null;

    private static bool HasMember(INamedTypeSymbol type, string name)
    {
        for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers(name).Any(static member => member is IMethodSymbol { Parameters.IsEmpty: true }))
            {
                return true;
            }
        }

        return false;
    }

    // A local count ends with its method, so only a field or a property counts. The name tells a count from
    // a position that a parser moves forward and back.
    private static ISymbol? Member(IOperation target) => target switch
    {
        IFieldReferenceOperation field when IsCountName(field.Field.Name) => field.Field.OriginalDefinition,
        IPropertyReferenceOperation { Arguments.IsEmpty: true } property when IsCountName(property.Property.Name) => property.Property.OriginalDefinition,
        _ => null,
    };

    private static bool IsCountName(string name)
        => name.Contains("lock", comparisonType: StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("count", comparisonType: StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("counter", comparisonType: StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("depth", comparisonType: StringComparison.OrdinalIgnoreCase);

    private static bool IsOne(IOperation value) => Unconverted(value).ConstantValue is { HasValue: true, Value: 1 };

    // The form of a narrow count: the member takes a conversion of itself plus or minus one.
    private static bool? StepOf(IOperation value, ISymbol member)
        => Unconverted(value) is IBinaryOperation { OperatorKind: BinaryOperatorKind.Add or BinaryOperatorKind.Subtract } step
            && IsOne(step.RightOperand)
            && SymbolEqualityComparer.Default.Equals(Member(Unconverted(step.LeftOperand)), y: member)
            ? step.OperatorKind == BinaryOperatorKind.Add
            : null;

    private static IOperation Unconverted(IOperation operation)
    {
        IOperation current = operation;
        while (current is IConversionOperation conversion)
        {
            current = conversion.Operand;
        }

        return current;
    }

    // A raise that sits in one branch of an if, with a lower in a finally that also runs when that branch did not.
    // An else that raises the same count keeps the if quiet. A finally inside another branch does not count.
    private static void ReportBranchRaises(OperationBlockAnalysisContext context, IBlockOperation body, Dictionary<SyntaxNode, CountChange> changes, HashSet<SyntaxNode> reported)
    {
        foreach (CountChange raise in changes.Values)
        {
            if (!raise.IsRaise || reported.Contains(raise.Operation.Syntax) || EnclosingConditional(raise.Operation) is not { } conditional || OtherBranchRaises(raise.Operation, raise: raise, changes: changes))
            {
                continue;
            }

            foreach (ITryOperation attempt in body.Descendants().OfType<ITryOperation>())
            {
                if (attempt.Finally is not { } finalizer || !FinallyFollows(attempt, finalizer: finalizer, conditional: conditional, raiseOperation: raise.Operation))
                {
                    continue;
                }

                if (UnconditionalLower(finalizer, raise: raise, changes: changes) is not { } lower || LowerIsClaimed(finalizer, conditional: conditional, raise: raise, unconditional: lower, changes: changes))
                {
                    continue;
                }

                context.ReportDiagnostic(Diagnostic.Create(BranchRule, location: raise.Operation.Syntax.GetLocation(), raise.Name, lower.Name));
                break;
            }
        }
    }

    private static IConditionalOperation? EnclosingConditional(IOperation operation)
    {
        for (IOperation? current = operation; current?.Parent is { } parent; current = parent)
        {
            if (parent is IConditionalOperation conditional && current != conditional.Condition)
            {
                return conditional;
            }
        }

        return null;
    }

    private static bool OtherBranchRaises(IOperation operation, CountChange raise, Dictionary<SyntaxNode, CountChange> changes)
    {
        for (IOperation? current = operation; current?.Parent is { } parent; current = parent)
        {
            if (current is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                break;
            }

            if (parent is not IConditionalOperation conditional || current == conditional.Condition)
            {
                continue;
            }

            IOperation? other = current == conditional.WhenTrue ? conditional.WhenFalse : conditional.WhenTrue;
            if (ContainsRaise(other, raise: raise, changes: changes))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsRaise(IOperation? branch, CountChange raise, Dictionary<SyntaxNode, CountChange> changes)
    {
        if (branch is null)
        {
            return false;
        }

        foreach (IOperation operation in branch.DescendantsAndSelf())
        {
            if (changes.TryGetValue(operation.Syntax, out CountChange? change) && change.IsRaise && change.Operation.Kind == operation.Kind && raise.SameCount(change))
            {
                return true;
            }
        }

        return false;
    }

    private static bool FinallyFollows(ITryOperation attempt, IOperation finalizer, IConditionalOperation conditional, IOperation raiseOperation)
    {
        if (finalizer.Syntax.SpanStart <= conditional.Syntax.Span.End || CountChange.FunctionOf(attempt) != CountChange.FunctionOf(raiseOperation))
        {
            return false;
        }

        for (IOperation? current = attempt.Parent; current is not null; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                break;
            }

            if (current == conditional)
            {
                return false;
            }

            if (current is IConditionalOperation other && Splits(other, attempt: attempt, raiseOperation: raiseOperation))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Splits(IConditionalOperation conditional, IOperation attempt, IOperation raiseOperation)
        => CountChange.BranchBelow(conditional, operation: attempt) is { } branch
            && branch != conditional.Condition
            && CountChange.BranchBelow(conditional, operation: raiseOperation) != branch;

    // The unconditional lower belongs to a raise outside the if when the finally also lowers under a condition.
    // That is the paired form for one object, and the same text as two objects of one class.
    private static bool LowerIsClaimed(IOperation finalizer, IConditionalOperation conditional, CountChange raise, CountChange unconditional, Dictionary<SyntaxNode, CountChange> changes)
    {
        if (!HasConditionalLower(finalizer, raise: raise, changes: changes))
        {
            return false;
        }

        foreach (CountChange other in changes.Values)
        {
            if (other.IsRaise && raise.SameCount(other) && other.Operation != raise.Operation && !IsInside(other.Operation, ancestor: conditional) && other.IsInFunctionOf(raise) && other.IsPairOf(unconditional))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasConditionalLower(IOperation finalizer, CountChange raise, Dictionary<SyntaxNode, CountChange> changes)
    {
        foreach (IOperation operation in finalizer.DescendantsAndSelf())
        {
            if (changes.TryGetValue(operation.Syntax, out CountChange? change) && !change.IsRaise && change.Operation.Kind == operation.Kind && raise.SameCount(change) && !IsUnconditional(operation, region: finalizer))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInside(IOperation operation, IOperation ancestor)
    {
        for (IOperation? current = operation; current is not null; current = current.Parent)
        {
            if (current == ancestor)
            {
                return true;
            }
        }

        return false;
    }

    private static CountChange? UnconditionalLower(IOperation finalizer, CountChange raise, Dictionary<SyntaxNode, CountChange> changes)
    {
        foreach (IOperation operation in finalizer.DescendantsAndSelf())
        {
            if (changes.TryGetValue(operation.Syntax, out CountChange? change)
                && !change.IsRaise
                && change.Operation.Kind == operation.Kind
                && raise.SameCount(change)
                && raise.IsPairOf(change)
                && IsUnconditional(operation, region: finalizer))
            {
                return change;
            }
        }

        return null;
    }

    private static bool IsUnconditional(IOperation operation, IOperation region)
    {
        for (IOperation? current = operation.Parent; current is not null && current != region; current = current.Parent)
        {
            if (current.Parent is IConditionalOperation conditional && current != conditional.Condition)
            {
                return false;
            }
        }

        return true;
    }
}
