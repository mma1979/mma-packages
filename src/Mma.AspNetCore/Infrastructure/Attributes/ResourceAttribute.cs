namespace Mma.AspNetCore.Infrastructure.Attributes;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public class ResourceAttribute : Attribute
{
    public string Name { get; }
    public ResourceAttribute(string name)
    {
        Name = name;
    }
}
