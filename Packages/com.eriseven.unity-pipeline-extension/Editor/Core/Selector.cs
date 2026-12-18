using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Upe
{
    // Small, bounded selector grammar. Walk logical parents without crossing the window's root.
    internal static class Selector
    {
        internal static IEnumerable<VisualElement> Walk(VisualElement root)
        {
            var stack = new Stack<VisualElement>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var node = stack.Pop();
                yield return node;
                if (node is IMGUIContainer) continue;
                for (var i = node.hierarchy.childCount - 1; i >= 0; i--) stack.Push(node.hierarchy[i]);
            }
        }

        internal static List<VisualElement> Find(VisualElement root, string selector)
        {
            if (string.IsNullOrWhiteSpace(selector) || selector.Length > 256)
                throw new Rejection("INVALID_SELECTOR");
            var tokens = selector.Replace(">", " > ").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 32) throw new Rejection("INVALID_SELECTOR");
            for (var i = 0; i < tokens.Length; i++)
            {
                var t = tokens[i];
                if (t == ">")
                {
                    if (i == 0 || i == tokens.Length - 1 || tokens[i-1] == ">")
                        throw new Rejection("INVALID_SELECTOR");
                    continue;
                }
                int start = t[0] == '#' || t[0] == '.' ? 1 : 0;
                if (t.Length == start || t.Skip(start).Any(c => !char.IsLetterOrDigit(c) && c != '-' && c != '_'))
                    throw new Rejection("INVALID_SELECTOR");
            }

            bool Matches(VisualElement node, string token) => token[0] switch
            {
                '#' => node.name == token.Substring(1),
                '.' => node.ClassListContains(token.Substring(1)),
                _ => node.GetType().Name == token
            };

            // Track every still-viable ancestor for selectors with repeated names.
            IEnumerable<VisualElement> Parents(VisualElement node, bool direct)
            {
                while (node != root && node.hierarchy.parent != null)
                {
                    node = node.hierarchy.parent;
                    yield return node;
                    if (direct) break;
                }
            }
            var candidates = Walk(root).Where(e => Matches(e, tokens[0])).ToList();
            for (int i = 1; i < tokens.Length && candidates.Count != 0; i++)
            {
                var direct = tokens[i] == ">";
                if (direct) i++;
                var previous = new HashSet<VisualElement>(candidates);
                candidates = Walk(root).Where(e =>
                    Matches(e, tokens[i]) && Parents(e, direct).Any(previous.Contains)).ToList();
            }
            return candidates;
        }
    }
}
