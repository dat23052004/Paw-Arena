using System;
using System.Globalization;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Closed arithmetic AST for the source drivers. Parses once; no eval/reflection or frame allocations.</summary>
    public sealed class CorrectiveExpression
    {
        private sealed class Node
        {
            public char Op;
            public double Value;
            public Node Left, Right;
            public double Evaluate(double a)
            {
                switch (Op)
                {
                    case 'a': return a;
                    case 'n': return Value;
                    case '+': return Left.Evaluate(a) + Right.Evaluate(a);
                    case '-': return Left.Evaluate(a) - Right.Evaluate(a);
                    case '*': return Left.Evaluate(a) * Right.Evaluate(a);
                    case '/': return Left.Evaluate(a) / Right.Evaluate(a);
                    case 'c': return Math.Cos(Left.Evaluate(a));
                    case 'm': return Math.Min(Left.Evaluate(a), Right.Evaluate(a));
                    case 'M': return Math.Max(Left.Evaluate(a), Right.Evaluate(a));
                    default: throw new InvalidOperationException("Unsupported corrective operation.");
                }
            }
        }
        private readonly string _text;
        private readonly Node _root;
        private int _position;
        public CorrectiveExpression(string expression)
        {
            _text = expression ?? throw new ArgumentNullException(nameof(expression));
            if (_text.Length > 2048) { throw new ArgumentException("Driver exceeds parser budget."); }
            _root = Sum(); Space();
            if (_position != _text.Length) { throw new FormatException("Unrecognized source driver suffix."); }
        }
        public float Evaluate(float radians)
        {
            var result = _root.Evaluate(radians);
            if (double.IsNaN(result) || double.IsInfinity(result)) { throw new ArithmeticException("Nonfinite corrective result."); }
            return (float)result;
        }
        private void Space() { while (_position < _text.Length && char.IsWhiteSpace(_text[_position])) { _position++; } }
        private bool Take(char c) { Space(); if (_position >= _text.Length || _text[_position] != c) { return false; } _position++; return true; }
        private void Require(char c) { if (!Take(c)) { throw new FormatException("Expected " + c); } }
        private Node Sum()
        {
            var n = Product();
            while (true)
            {
                if (Take('+')) { n = new Node { Op = '+', Left = n, Right = Product() }; }
                else if (Take('-')) { n = new Node { Op = '-', Left = n, Right = Product() }; }
                else { return n; }
            }
        }
        private Node Product()
        {
            var n = Atom();
            while (true)
            {
                if (Take('*')) { n = new Node { Op = '*', Left = n, Right = Atom() }; }
                else if (Take('/')) { n = new Node { Op = '/', Left = n, Right = Atom() }; }
                else { return n; }
            }
        }
        private Node Atom()
        {
            if (Take('-')) { return new Node { Op = '-', Left = new Node { Op = 'n' }, Right = Atom() }; }
            if (Take('(')) { var n = Sum(); Require(')'); return n; }
            Space(); var start = _position;
            while (_position < _text.Length && (char.IsDigit(_text[_position]) || _text[_position] == '.')) { _position++; }
            if (_position > start) { return new Node { Op = 'n', Value = double.Parse(_text.Substring(start, _position - start), CultureInfo.InvariantCulture) }; }
            while (_position < _text.Length && char.IsLetter(_text[_position])) { _position++; }
            var word = _text.Substring(start, _position - start);
            if (word == "a") { return new Node { Op = 'a' }; }
            if (word == "pi") { return new Node { Op = 'n', Value = Math.PI }; }
            if (word != "cos" && word != "min" && word != "max") { throw new FormatException("Driver function not whitelisted: " + word); }
            Require('('); var left = Sum(); Node right = null;
            if (word != "cos") { Require(','); right = Sum(); }
            Require(')'); return new Node { Op = word == "cos" ? 'c' : word == "min" ? 'm' : 'M', Left = left, Right = right };
        }
    }
}
