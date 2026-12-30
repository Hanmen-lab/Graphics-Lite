// Source-only audit: never loads the plugin or executes Unity/game code.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text.Json;

var repo = Path.GetFullPath(args[0]);
var classes = new List<object>();
var uncovered = new List<string>();
foreach (var file in Directory.GetFiles(Path.Combine(repo, "src/HS2PostProcessing/Modules"), "*.cs"))
{
    var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file));
    foreach (var c in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
    {
        var props = c.Members.OfType<PropertyDeclarationSyntax>().ToDictionary(p => p.Identifier.Text, p => p.ExpressionBody?.Expression.ToString() ?? p.AccessorList?.ToString());
        if (!props.ContainsKey("Id")) continue;
        var methods = c.Members.OfType<MethodDeclarationSyntax>().ToArray();
        foreach (var creation in c.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Where(n => n.Type.ToString().Split('<')[0].EndsWith("Param")))
        {
            if (creation.Ancestors().OfType<ConstructorDeclarationSyntax>().Any()) continue;
            var method = creation.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
            if (method != null && c.Members.OfType<ConstructorDeclarationSyntax>().Any(ctor => ctor.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(i => i.Expression.ToString() == method.Identifier.Text))) continue;
            uncovered.Add($"{file}:{tree.GetLineSpan(creation.Span).StartLinePosition.Line + 1}: {creation.Type}");
        }
        var sites = new List<object>();
        object Site(SyntaxNode node, string type, IEnumerable<(string Name, string Value)> arguments, string helper = "")
        {
            var statement = node.Ancestors().OfType<StatementSyntax>().FirstOrDefault();
            var parents = node.Ancestors().TakeWhile(n => n != c).ToArray();
            return new { type, arguments = arguments.Select(a => new { name = a.Name, value = a.Value }).ToArray(), helper,
                line = tree.GetLineSpan(node.Span).StartLinePosition.Line + 1,
                statement = statement?.ToString(),
                conditions = parents.OfType<IfStatementSyntax>().Select(n => n.Condition.ToString()).ToArray(),
                loops = parents.OfType<ForStatementSyntax>().Select(n => n.Condition?.ToString()).Reverse().ToArray() };
        }
        foreach (var ctor in c.Members.OfType<ConstructorDeclarationSyntax>())
        {
            foreach (var n in ctor.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Where(n => n.Type.ToString().Contains("Param") && !n.Type.ToString().Contains("[")))
                sites.Add(Site(n, n.Type.ToString(), n.ArgumentList.Arguments.Select(a => (a.NameColon?.Name.ToString() ?? "", a.Expression.ToString()))));
            foreach (var call in ctor.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var name = call.Expression.ToString();
                if (name == "Switch")
                {
                    sites.Add(Site(call, "BoolParam", new[] { ("key", "\"Enabled\""), ("value", call.ArgumentList.Arguments[0].ToString()) }));
                    continue;
                }
                var factory = methods.FirstOrDefault(m => m.Identifier.Text == name && m.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Any(n => n.Type.ToString().EndsWith("Param")));
                if (factory == null) continue;
                var bindings = factory.ParameterList.Parameters.ToDictionary(p => p.Identifier.Text, p => p.Default?.Value.ToString() ?? "null");
                int at = 0;
                foreach (var a in call.ArgumentList.Arguments)
                {
                    var key = a.NameColon?.Name.ToString() ?? factory.ParameterList.Parameters[at].Identifier.Text;
                    bindings[key] = a.Expression.ToString(); at++;
                }
                var creation = factory.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().First(n => n.Type.ToString().EndsWith("Param"));
                string Substitute(ExpressionSyntax expression) => new ReplaceIdentifiers(bindings).Visit(expression).ToString();
                sites.Add(Site(call, creation.Type.ToString(), creation.ArgumentList.Arguments.Select(a => (a.NameColon?.Name.ToString() ?? "", Substitute(a.Expression))), factory.ToString()));
            }
        }
        classes.Add(new { name = c.Identifier.Text, file = Path.GetRelativePath(repo, file).Replace('\\','/'), props,
            objectModule = c.BaseList?.ToString().Contains("ObjectModule") == true,
            factories = methods.Where(m => m.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Any(n => n.Type.ToString().Contains("Param"))).Select(m => m.Identifier.Text).ToArray(),
            actions = c.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(i => i.Expression.ToString() == "Action").Select(i => i.ArgumentList.Arguments.FirstOrDefault()?.ToString()).ToArray(),
            sites });
    }
}
File.WriteAllText(args[1], JsonSerializer.Serialize(classes, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"Read {classes.Count} module classes.");
if (uncovered.Count > 0) throw new Exception("Review uncovered parameter allocations: " + string.Join("; ", uncovered));

sealed class ReplaceIdentifiers(Dictionary<string,string> bindings) : CSharpSyntaxRewriter
{
    public override SyntaxNode VisitIdentifierName(IdentifierNameSyntax node) => bindings.TryGetValue(node.Identifier.Text, out var value)
        ? SyntaxFactory.ParseExpression(value).WithTriviaFrom(node) : base.VisitIdentifierName(node);
}
