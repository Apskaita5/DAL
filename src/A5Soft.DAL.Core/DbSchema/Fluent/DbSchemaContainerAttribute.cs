using System;

namespace A5Soft.DAL.Core.DbSchema.Fluent
{
    /// <summary>
    /// Marks a class that contains descriptions of database tables, i.e. static fields of type <see cref="TableBuilder"/>;
    /// such classes are found by <see cref="SchemaFactory.FindSchema"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class DbSchemaContainerAttribute : Attribute { }
}
