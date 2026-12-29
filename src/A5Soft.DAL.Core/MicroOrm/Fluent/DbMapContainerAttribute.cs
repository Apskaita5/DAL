using System;

namespace A5Soft.DAL.Core.MicroOrm.Fluent
{
    /// <summary>
    /// Marks a class that contains maps of business objects, i.e. static fields of type <see cref="EntityMapBuilder{T}"/>;
    /// such classes are found by MapFactory.FindMaps.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class DbMapContainerAttribute : Attribute { }
}
