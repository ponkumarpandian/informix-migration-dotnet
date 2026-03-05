using System;
using System.Linq;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using IBM.EntityFrameworkCore;

class Program
{
    static void Main()
    {
        var methods = typeof(IBM.EntityFrameworkCore.IBMEntityFrameworkCoreExtensions)
            .GetMethods(BindingFlags.Static | BindingFlags.Public)
            .Where(m => m.Name == "UseDb2");

        foreach (var m in methods)
        {
            var p = string.Join(", ", m.GetParameters().Select(x => $"{x.ParameterType.Name} {x.Name}"));
            Console.WriteLine($"{m.Name}({p})");
        }
    }
}
