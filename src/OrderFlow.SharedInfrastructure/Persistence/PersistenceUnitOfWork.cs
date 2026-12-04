using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace OrderFlow.SharedInfrastructure.Persistence
{
    public class PersistenceUnitOfWork<T>(T db) : IUnitOfWork where T : DbContext
    {
        public async Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
