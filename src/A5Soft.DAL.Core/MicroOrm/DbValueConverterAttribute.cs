using System;

namespace A5Soft.DAL.Core.MicroOrm
{
    /// <summary>
    /// Marks the default converter for all the properties of its type, see <see cref="IDbValueConverter{TProperty, TDatabase}"/>;
    /// such classes are found by MapFactory.FindMaps. The class can have the same type parameters as the type
    /// of the property, e.g. IdentityConverter{T} for DomainEntityIdentity{T}.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class DbValueConverterAttribute : Attribute { }
}
