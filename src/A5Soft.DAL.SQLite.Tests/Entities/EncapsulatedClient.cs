using System;

namespace A5Soft.DAL.SQLite.Test.Entities
{
    /// <summary>
    /// A business object that nobody can change from outside.
    /// </summary>
    public class EncapsulatedClient
    {
#pragma warning disable CS0649 // set by the DAL
        private string _email;
#pragma warning restore CS0649


        private EncapsulatedClient() { }


        public Guid? Id { get; private set; }

        public string Name { get; private set; }

        public string Email => _email;

        public decimal Balance { get; protected set; }

        /// <summary>
        /// Set after the client is loaded.
        /// </summary>
        public string Title { get; private set; }


        internal void SetTitle() => Title = $"{Name} ({_email})";
    }
}
