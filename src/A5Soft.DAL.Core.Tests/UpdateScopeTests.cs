using A5Soft.DAL.Core.MicroOrm;
using A5Soft.DAL.Core.MicroOrm.Core;
using FluentAssertions;
using System;
using System.Collections.Generic;
using Xunit;

namespace A5Soft.DAL.Core.Test
{
    public class UpdateScopeTests
    {
        [Fact]
        public void Children_with_scope_0_would_never_be_saved_if_the_scopes_are_flags()
            => FluentActions.Invoking(() => new OrmEntityMap<Invoice>(null)).Should().Throw<InvalidOperationException>()
                .WithMessage("*a child with the update scope 0*");


        private class Line { }

        private class Invoice
        {
            private static readonly IdentityMapParentGuid<Invoice> _identityMap =
                new IdentityMapParentGuid<Invoice>("invoices", "id", nameof(Id), () => new Invoice(), x => x.Id,
                    (x, v) => x.Id = v, scopeIsFlag: true);
            private static readonly FieldMapString<Invoice> _numberMap =
                new FieldMapString<Invoice>("number", nameof(Number), (x, v) => x.Number = v, x => x.Number,
                    FieldPersistenceType.CRUD);
            private static readonly ChildListMap<Invoice, Line> _linesMap =
                new ChildListMap<Invoice, Line>(nameof(Lines), x => x.Lines, (x, v) => x.Lines = v, l => true, l => true,
                    updateScope: 0);

            public Guid? Id { get; set; }

            public string Number { get; set; }

            public List<Line> Lines { get; set; }
        }
    }
}
