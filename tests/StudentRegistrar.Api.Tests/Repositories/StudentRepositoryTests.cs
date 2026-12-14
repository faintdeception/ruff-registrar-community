using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StudentRegistrar.Data;
using StudentRegistrar.Data.Repositories;
using StudentRegistrar.Models;
using Xunit;

namespace StudentRegistrar.Api.Tests.Repositories;

public class StudentRepositoryTests
{
    [Fact]
    public async Task DeleteAsync_WhenAnotherContextDeletedStudent_ReturnsFalse()
    {
        var options = new DbContextOptionsBuilder<StudentRegistrarDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var student = new Student { Id = Guid.NewGuid(), AccountHolderId = Guid.NewGuid() };

        await using var first = new StudentRegistrarDbContext(options);
        first.Students.Add(student);
        await first.SaveChangesAsync();

        await using var second = new StudentRegistrarDbContext(options);
        Assert.True(await new StudentRepository(second).DeleteAsync(student.Id));

        Assert.False(await new StudentRepository(first).DeleteAsync(student.Id));
        Assert.Equal(EntityState.Detached, first.Entry(student).State);
        Assert.Equal(0, await first.SaveChangesAsync());
    }

    [Fact]
    public async Task DeleteAsync_WhenConcurrencyFailureDoesNotIdentifyStudent_Throws()
    {
        var interceptor = new ConcurrencyFailureInterceptor();
        var options = new DbContextOptionsBuilder<StudentRegistrarDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(interceptor)
            .Options;

        await using var context = new StudentRegistrarDbContext(options);
        var student = new Student { Id = Guid.NewGuid(), AccountHolderId = Guid.NewGuid() };
        context.Students.Add(student);
        await context.SaveChangesAsync();
        interceptor.Enabled = true;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => new StudentRepository(context).DeleteAsync(student.Id));
    }

    [Fact]
    public async Task DeleteAsync_WhenOtherChangesArePending_ThrowsConcurrencyFailure()
    {
        var options = new DbContextOptionsBuilder<StudentRegistrarDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var student = new Student { Id = Guid.NewGuid(), AccountHolderId = Guid.NewGuid() };
        var otherStudent = new Student { Id = Guid.NewGuid(), AccountHolderId = Guid.NewGuid() };

        await using var first = new StudentRegistrarDbContext(options);
        first.Students.AddRange(student, otherStudent);
        await first.SaveChangesAsync();

        await using var second = new StudentRegistrarDbContext(options);
        Assert.True(await new StudentRepository(second).DeleteAsync(student.Id));
        otherStudent.FirstName = "Changed";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => new StudentRepository(first).DeleteAsync(student.Id));
    }

    private sealed class ConcurrencyFailureInterceptor : SaveChangesInterceptor
    {
        public bool Enabled { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Enabled)
            {
                throw new DbUpdateConcurrencyException("Simulated concurrency failure");
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
