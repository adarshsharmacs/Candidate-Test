using Microsoft.EntityFrameworkCore;
using CandidateAI.Web.Models;

namespace CandidateAI.Web.Data;

public class CandidateContext : DbContext
{
    public CandidateContext(DbContextOptions<CandidateContext> options) : base(options)
    {
    }

    public DbSet<SavedCandidate> SavedCandidates { get; set; }
    public DbSet<SavedSearch> SavedSearches { get; set; }
    public DbSet<InboundApplicant> InboundApplicants { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SavedCandidate>().ToTable("SavedCandidates");
        modelBuilder.Entity<SavedSearch>().ToTable("SavedSearches");
        modelBuilder.Entity<InboundApplicant>().ToTable("InboundApplicants");
    }
}
