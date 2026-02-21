using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Repositories;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Repositories
{
    public class JsonLabelRepositoryTests : IDisposable
    {
        private readonly List<string> _tempFiles = new List<string>();

        private string CreateTempFilePath()
        {
            // Use a dedicated temp path that doesn't yet exist so constructor creates the file
            var path = Path.Combine(Path.GetTempPath(), $"labels_{Guid.NewGuid():N}.json");
            _tempFiles.Add(path);
            return path;
        }

        private JsonLabelRepository CreateRepository(string? filePath = null)
        {
            filePath ??= CreateTempFilePath();
            return new JsonLabelRepository(filePath);
        }

        private static SensitivityLabel CreateLabel(
            string id = "label-1",
            string name = "Label One",
            LabelPriority priority = LabelPriority.Internal,
            bool isActive = true) =>
            new SensitivityLabel
            {
                Id = id,
                Name = name,
                Priority = priority,
                IsActive = isActive,
                Protection = new ProtectionSettings(),
                CustomProperties = new Dictionary<string, string>()
            };

        public void Dispose()
        {
            foreach (var file in _tempFiles)
            {
                try
                {
                    if (File.Exists(file))
                        File.Delete(file);
                }
                catch
                {
                    // Best-effort cleanup
                }
            }
        }

        // --- Constructor tests ---

        [Fact]
        public void Constructor_CreatesEmptyJsonFileIfNotExists()
        {
            var path = CreateTempFilePath();
            Assert.False(File.Exists(path));

            _ = new JsonLabelRepository(path);

            Assert.True(File.Exists(path));
            var content = File.ReadAllText(path);
            Assert.Equal("[]", content);
        }

        [Fact]
        public void Constructor_NullFilePath_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new JsonLabelRepository(null!));
        }

        [Fact]
        public void Constructor_CreatesDirectoryIfNeeded()
        {
            var dir = Path.Combine(Path.GetTempPath(), $"testdir_{Guid.NewGuid():N}");
            var path = Path.Combine(dir, "labels.json");
            _tempFiles.Add(path);

            try
            {
                Assert.False(Directory.Exists(dir));

                _ = new JsonLabelRepository(path);

                Assert.True(Directory.Exists(dir));
                Assert.True(File.Exists(path));
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        // --- GetByIdAsync tests ---

        [Fact]
        public async Task GetByIdAsync_NullId_ReturnsNull()
        {
            var repo = CreateRepository();
            var result = await repo.GetByIdAsync(null!);
            Assert.Null(result);
        }

        [Fact]
        public async Task GetByIdAsync_WhitespaceId_ReturnsNull()
        {
            var repo = CreateRepository();
            var result = await repo.GetByIdAsync("   ");
            Assert.Null(result);
        }

        [Fact]
        public async Task GetByIdAsync_NonExistingId_ReturnsNull()
        {
            var repo = CreateRepository();
            var result = await repo.GetByIdAsync("does-not-exist");
            Assert.Null(result);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsLabel()
        {
            var repo = CreateRepository();
            var label = CreateLabel(id: "find-me");
            await repo.CreateAsync(label);

            var result = await repo.GetByIdAsync("find-me");

            Assert.NotNull(result);
            Assert.Equal("find-me", result!.Id);
        }

        // --- GetByNameAsync tests ---

        [Fact]
        public async Task GetByNameAsync_NullName_ReturnsNull()
        {
            var repo = CreateRepository();
            var result = await repo.GetByNameAsync(null!);
            Assert.Null(result);
        }

        [Fact]
        public async Task GetByNameAsync_WhitespaceName_ReturnsNull()
        {
            var repo = CreateRepository();
            var result = await repo.GetByNameAsync("   ");
            Assert.Null(result);
        }

        [Fact]
        public async Task GetByNameAsync_NonExistingName_ReturnsNull()
        {
            var repo = CreateRepository();
            var result = await repo.GetByNameAsync("Ghost Label");
            Assert.Null(result);
        }

        [Fact]
        public async Task GetByNameAsync_ExistingName_ReturnsLabel()
        {
            var repo = CreateRepository();
            var label = CreateLabel(id: "name-test", name: "My Special Label");
            await repo.CreateAsync(label);

            var result = await repo.GetByNameAsync("My Special Label");

            Assert.NotNull(result);
            Assert.Equal("My Special Label", result!.Name);
        }

        [Fact]
        public async Task GetByNameAsync_CaseInsensitiveMatch_ReturnsLabel()
        {
            var repo = CreateRepository();
            var label = CreateLabel(id: "ci-test", name: "Case Insensitive Label");
            await repo.CreateAsync(label);

            var result = await repo.GetByNameAsync("case insensitive label");

            Assert.NotNull(result);
            Assert.Equal("ci-test", result!.Id);
        }

        // --- GetAllAsync tests ---

        [Fact]
        public async Task GetAllAsync_EmptyRepository_ReturnsEmptyCollection()
        {
            var repo = CreateRepository();
            var result = await repo.GetAllAsync();
            Assert.Empty(result);
        }

        [Fact]
        public async Task GetAllAsync_ReturnsAllLabels()
        {
            var repo = CreateRepository();
            await repo.CreateAsync(CreateLabel("a1", "Label A"));
            await repo.CreateAsync(CreateLabel("b2", "Label B"));
            await repo.CreateAsync(CreateLabel("c3", "Label C"));

            var result = (await repo.GetAllAsync()).ToList();

            Assert.Equal(3, result.Count);
        }

        // --- CreateAsync tests ---

        [Fact]
        public async Task CreateAsync_NullLabel_ThrowsArgumentNullException()
        {
            var repo = CreateRepository();
            await Assert.ThrowsAsync<ArgumentNullException>(() => repo.CreateAsync(null!));
        }

        [Fact]
        public async Task CreateAsync_SetsCreatedAtAndUpdatedAt()
        {
            var repo = CreateRepository();
            var before = DateTime.UtcNow.AddSeconds(-1);
            var label = CreateLabel("ts-test", "Timestamp Test");
            // Set old timestamps to verify they get overwritten
            label.CreatedAt = DateTime.UtcNow.AddDays(-10);
            label.UpdatedAt = DateTime.UtcNow.AddDays(-10);

            var created = await repo.CreateAsync(label);
            var after = DateTime.UtcNow.AddSeconds(1);

            Assert.True(created.CreatedAt >= before && created.CreatedAt <= after);
            Assert.True(created.UpdatedAt >= before && created.UpdatedAt <= after);
        }

        [Fact]
        public async Task CreateAsync_DuplicateId_ThrowsArgumentException()
        {
            var repo = CreateRepository();
            var label1 = CreateLabel("dup-id", "Label One");
            await repo.CreateAsync(label1);

            var label2 = CreateLabel("dup-id", "Label Two");
            var ex = await Assert.ThrowsAsync<ArgumentException>(() => repo.CreateAsync(label2));
            Assert.Contains("dup-id", ex.Message);
        }

        [Fact]
        public async Task CreateAsync_DuplicateName_ThrowsArgumentException()
        {
            var repo = CreateRepository();
            var label1 = CreateLabel("id-one", "Same Name");
            await repo.CreateAsync(label1);

            var label2 = CreateLabel("id-two", "Same Name");
            var ex = await Assert.ThrowsAsync<ArgumentException>(() => repo.CreateAsync(label2));
            Assert.Contains("Same Name", ex.Message);
        }

        // --- UpdateAsync tests ---

        [Fact]
        public async Task UpdateAsync_NullLabel_ThrowsArgumentNullException()
        {
            var repo = CreateRepository();
            await Assert.ThrowsAsync<ArgumentNullException>(() => repo.UpdateAsync(null!));
        }

        [Fact]
        public async Task UpdateAsync_NonExistingId_ThrowsArgumentException()
        {
            var repo = CreateRepository();
            var label = CreateLabel("ghost-id", "Ghost");
            var ex = await Assert.ThrowsAsync<ArgumentException>(() => repo.UpdateAsync(label));
            Assert.Contains("ghost-id", ex.Message);
        }

        [Fact]
        public async Task UpdateAsync_DuplicateNameDifferentId_ThrowsArgumentException()
        {
            var repo = CreateRepository();
            await repo.CreateAsync(CreateLabel("id-a", "Name A"));
            var labelB = await repo.CreateAsync(CreateLabel("id-b", "Name B"));

            // Try to rename label B to "Name A" which already belongs to label A
            labelB.Name = "Name A";
            var ex = await Assert.ThrowsAsync<ArgumentException>(() => repo.UpdateAsync(labelB));
            Assert.Contains("Name A", ex.Message);
        }

        [Fact]
        public async Task UpdateAsync_PreservesCreatedAt_AndUpdatesUpdatedAt()
        {
            var repo = CreateRepository();
            var label = CreateLabel("update-ts", "Update Timestamp");
            var created = await repo.CreateAsync(label);
            var originalCreatedAt = created.CreatedAt;

            await Task.Delay(10); // Ensure time passes
            created.Name = "Updated Name";
            var updated = await repo.UpdateAsync(created);

            Assert.Equal(originalCreatedAt, updated.CreatedAt);
            Assert.True(updated.UpdatedAt >= originalCreatedAt);
        }

        [Fact]
        public async Task UpdateAsync_ChangesArePersisted()
        {
            var repo = CreateRepository();
            var label = await repo.CreateAsync(CreateLabel("persist-id", "Old Name"));

            label.Name = "New Name";
            await repo.UpdateAsync(label);

            var found = await repo.GetByIdAsync("persist-id");
            Assert.Equal("New Name", found!.Name);
        }

        // --- DeleteAsync tests ---

        [Fact]
        public async Task DeleteAsync_NullId_ReturnsFalse()
        {
            var repo = CreateRepository();
            var result = await repo.DeleteAsync(null!);
            Assert.False(result);
        }

        [Fact]
        public async Task DeleteAsync_WhitespaceId_ReturnsFalse()
        {
            var repo = CreateRepository();
            var result = await repo.DeleteAsync("  ");
            Assert.False(result);
        }

        [Fact]
        public async Task DeleteAsync_NonExistingId_ReturnsFalse()
        {
            var repo = CreateRepository();
            var result = await repo.DeleteAsync("missing-id");
            Assert.False(result);
        }

        [Fact]
        public async Task DeleteAsync_ExistingId_ReturnsTrueAndLabelIsGone()
        {
            var repo = CreateRepository();
            await repo.CreateAsync(CreateLabel("delete-me", "To Delete"));

            var result = await repo.DeleteAsync("delete-me");

            Assert.True(result);
            var found = await repo.GetByIdAsync("delete-me");
            Assert.Null(found);
        }

        // --- GetByPriorityAsync tests ---

        [Fact]
        public async Task GetByPriorityAsync_ReturnsOnlyMatchingPriority()
        {
            var repo = CreateRepository();
            await repo.CreateAsync(CreateLabel("pub-1", "Public One", LabelPriority.Public));
            await repo.CreateAsync(CreateLabel("int-1", "Internal One", LabelPriority.Internal));
            await repo.CreateAsync(CreateLabel("int-2", "Internal Two", LabelPriority.Internal));
            await repo.CreateAsync(CreateLabel("conf-1", "Confidential One", LabelPriority.Confidential));

            var internals = (await repo.GetByPriorityAsync(LabelPriority.Internal)).ToList();

            Assert.Equal(2, internals.Count);
            Assert.All(internals, l => Assert.Equal(LabelPriority.Internal, l.Priority));
        }

        [Fact]
        public async Task GetByPriorityAsync_NoPriorityMatch_ReturnsEmpty()
        {
            var repo = CreateRepository();
            await repo.CreateAsync(CreateLabel("pub-1", "Public One", LabelPriority.Public));

            var result = await repo.GetByPriorityAsync(LabelPriority.Restricted);

            Assert.Empty(result);
        }

        // --- GetActiveAsync tests ---

        [Fact]
        public async Task GetActiveAsync_ReturnsOnlyActiveLabels()
        {
            var repo = CreateRepository();
            await repo.CreateAsync(CreateLabel("active-1", "Active One", isActive: true));
            await repo.CreateAsync(CreateLabel("inactive-1", "Inactive One", isActive: false));
            await repo.CreateAsync(CreateLabel("active-2", "Active Two", isActive: true));

            var actives = (await repo.GetActiveAsync()).ToList();

            Assert.Equal(2, actives.Count);
            Assert.All(actives, l => Assert.True(l.IsActive));
        }

        // --- ExistsAsync tests ---

        [Fact]
        public async Task ExistsAsync_ExistingId_ReturnsTrue()
        {
            var repo = CreateRepository();
            await repo.CreateAsync(CreateLabel("exists-id", "Exists"));

            var result = await repo.ExistsAsync("exists-id");

            Assert.True(result);
        }

        [Fact]
        public async Task ExistsAsync_NonExistingId_ReturnsFalse()
        {
            var repo = CreateRepository();
            var result = await repo.ExistsAsync("no-such-id");
            Assert.False(result);
        }

        [Fact]
        public async Task ExistsAsync_NullId_ReturnsFalse()
        {
            var repo = CreateRepository();
            var result = await repo.ExistsAsync(null!);
            Assert.False(result);
        }

        [Fact]
        public async Task ExistsAsync_WhitespaceId_ReturnsFalse()
        {
            var repo = CreateRepository();
            var result = await repo.ExistsAsync("   ");
            Assert.False(result);
        }

        // --- GetCountAsync tests ---

        [Fact]
        public async Task GetCountAsync_EmptyRepository_ReturnsZero()
        {
            var repo = CreateRepository();
            var count = await repo.GetCountAsync();
            Assert.Equal(0, count);
        }

        [Fact]
        public async Task GetCountAsync_AfterAddingLabels_ReturnsCorrectCount()
        {
            var repo = CreateRepository();
            await repo.CreateAsync(CreateLabel("c1", "Count One"));
            await repo.CreateAsync(CreateLabel("c2", "Count Two"));
            await repo.CreateAsync(CreateLabel("c3", "Count Three"));

            var count = await repo.GetCountAsync();

            Assert.Equal(3, count);
        }

        [Fact]
        public async Task GetCountAsync_AfterDeletion_DecreasesCount()
        {
            var repo = CreateRepository();
            await repo.CreateAsync(CreateLabel("d1", "Delete One"));
            await repo.CreateAsync(CreateLabel("d2", "Delete Two"));

            await repo.DeleteAsync("d1");

            var count = await repo.GetCountAsync();
            Assert.Equal(1, count);
        }

        // --- Persistence across instances ---

        [Fact]
        public async Task Repository_DataPersistsAcrossInstances()
        {
            var path = CreateTempFilePath();
            var repo1 = new JsonLabelRepository(path);
            await repo1.CreateAsync(CreateLabel("persist-cross", "Persist Across"));

            // Create a second repository instance pointing to the same file
            var repo2 = new JsonLabelRepository(path);
            var found = await repo2.GetByIdAsync("persist-cross");

            Assert.NotNull(found);
            Assert.Equal("Persist Across", found!.Name);
        }
    }
}
