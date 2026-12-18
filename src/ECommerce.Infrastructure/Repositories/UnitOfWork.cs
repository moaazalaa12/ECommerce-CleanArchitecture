using Application.Exceptions;
using ECommerce.Domain.Entities.CatalogEntities;
using ECommerce.Domain.Interfaces;
using ECommerce.Infrastructure.Persistence.DbContext;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace ECommerce.Infrastructure.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<UnitOfWork> _logger;
    private IDbContextTransaction? _transaction;
    public UnitOfWork(ApplicationDbContext context, ILogger<UnitOfWork> logger)
    {
        _dbContext = context;
        _logger = logger;
    }

    public async Task<int> SaveChangesAsync(
    CancellationToken cancellationToken = default)
    {
        try
        {
            return await _dbContext.SaveChangesAsync(
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
            when (ex.Entries.Any(e => e.Entity is Category))
        {
            throw new ConflictException(
                "The category has been modified by another request. " +
                "Please refresh and try again.",
                ex);
        }
        catch (DbUpdateConcurrencyException ex)
            when (ex.Entries.Any(e => e.Entity is Brand))
        {
            throw new ConflictException(
                "The brand has been modified by another request. " +
                "Please refresh and try again.",
                ex);
        }
        catch (DbUpdateException ex)
            when (IsUniqueIndexConflict(
                ex, "IX_Categories_ParentCategoryId_Name"))
        {
            throw new ConflictException(
                "A category with this name already exists under the same parent.",
                ex);
        }
        catch (DbUpdateException ex)
            when (IsUniqueIndexConflict(ex, "IX_Brands_Name"))
        {
            throw new ConflictException(
                "A brand with this name already exists.",
                ex);
        }
    }



    private static bool IsUniqueIndexConflict(
            DbUpdateException exception,
            string indexName)
    {
        if (exception.InnerException is not SqlException sqlException)
            return false;

        return sqlException.Errors
            .Cast<SqlError>()
            .Any(error =>
                error.Number == 2601 &&
                error.Message.Contains(
                    $"'{indexName}'",
                    StringComparison.OrdinalIgnoreCase));
    }


    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        _transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task CommitAsync(
                    CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);

            if (_transaction != null)
            {
                await _transaction.CommitAsync(cancellationToken);
                await _transaction.DisposeAsync();
                _transaction = null;
            }
        }
        catch
        {
            try
            {
                await RollbackAsync(CancellationToken.None);
            }
            catch (Exception rollbackException)
            {
                _logger.LogError(
                    rollbackException,
                    "Failed to roll back transaction.");
            }

            throw;
        }
    }

    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction != null)
        {
            await _transaction.RollbackAsync(cancellationToken);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public void Dispose()
    {
        _transaction?.Dispose();
        _dbContext.Dispose();
    }
}