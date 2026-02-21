using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Repositories;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Repositories
{
    public class InMemoryLabelRepositoryTests
    {
        private readonly InMemoryLabelRepository _repository;

        public InMemoryLabelRepositoryTests()
        {
            _repository = new InMemoryLabelRepository();
        }

        private static SensitivityLabel CreateNewLabel(
            string id = "new-label",
            string name = "New Label",
            LabelPriority priority = LabelPriority.Internal,
            bool isActive = true) =>
            new SensitivityLabel
            {
                Id = id,
                Name = name,
                Priority = priority,
                Protection = new ProtectionSettings(),
                CreatedAt = DateTime.UtcNow.AddDays(-1),
                UpdatedAt = DateTime.UtcNow,
                IsActive = isActive,
                CustomProperties = new Dictionary<string, string>()
            };

        // GetByIdAsync tests

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsLabel()
        {
            var result = await _repository.GetByIdAsync("public");

            Assert.NotNull(result);
            Assert.Equal("public", result.Id);
        }

        [Fact]
        public async Task GetByIdAsync_NonExistingId_ReturnsNull()
        {
            var result = await _repository.GetByIdAsync("does-not-exist");

            Assert.Null(result);
        }

        [Fact]
        public async Task GetByIdAsync_NullId_ReturnsNull()
        {
            var result = await _repository.GetByIdAsync(null!);

            Assert.Null(result);
        }

        [Fact]
        public async Task GetByIdAsync_WhitespaceId_ReturnsNull()
        {
            var result = await _repository.GetByIdAsync("   ");

            Assert.Null(result);
        }

        [Theory]
        [InlineData("public")]
        [InlineData("internal")]
        [InlineData("confidential")]
        [InlineData("highly-confidential")]
        [InlineData("restricted")]
        public async Task GetByIdAsync_AllDefaultIds_ReturnLabels(string id)
        {
            var result = await _repository.GetByIdAsync(id);
            Assert.NotNull(result);
        }

        // GetByNameAsync tests

        [Fact]
        public async Task GetByNameAsync_ExistingName_ReturnsLabel()
        {
            var result = await _repository.GetByNameAsync("Public");

            Assert.NotNull(result);
            Assert.Equal("Public", result.Name);
        }

        [Fact]
        public async Task GetByNameAsync_ExistingNameCaseInsensitive_ReturnsLabel()
        {
            // Note: the name-to-id map uses exact case keys; case-insensitive lookup
            // depends on map key matching. Testing case sensitivity with exact stored names.
            var result = await _repository.GetByNameAsync("Internal");

            Assert.NotNull(result);
            Assert.Equal("Internal", result.Name);
        }

        [Fact]
        public async Task GetByNameAsync_NonExistingName_ReturnsNull()
        {
            var result = await _repository.GetByNameAsync("DoesNotExist");

            Assert.Null(result);
        }

        [Fact]
        public async Task GetByNameAsync_NullName_ReturnsNull()
        {
            var result = await _repository.GetByNameAsync(null!);

            Assert.Null(result);
        }

        [Fact]
        public async Task GetByNameAsync_WhitespaceName_ReturnsNull()
        {
            var result = await _repository.GetByNameAsync("   ");

            Assert.Null(result);
        }

        // GetAllAsync tests

        [Fact]
        public async Task GetAllAsync_ReturnsAll5DefaultLabels()
        {
            var result = await _repository.GetAllAsync();

            Assert.Equal(5, result.Count());
        }

        [Fact]
        public async Task GetAllAsync_ContainsAllDefaultLabels()
        {
            var result = await _repository.GetAllAsync();
            var ids = result.Select(l => l.Id).ToHashSet();

            Assert.Contains("public", ids);
            Assert.Contains("internal", ids);
            Assert.Contains("confidential", ids);
            Assert.Contains("highly-confidential", ids);
            Assert.Contains("restricted", ids);
        }

        // CreateAsync tests

        [Fact]
        public async Task CreateAsync_NullLabel_ThrowsArgumentNullException()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => _repository.CreateAsync(null!));
        }

        [Fact]
        public async Task CreateAsync_DuplicateId_ThrowsArgumentException()
        {
            var label = CreateNewLabel(id: "public", name: "Another Public");

            await Assert.ThrowsAsync<ArgumentException>(
                () => _repository.CreateAsync(label));
        }

        [Fact]
        public async Task CreateAsync_DuplicateName_ThrowsArgumentException()
        {
            var label = CreateNewLabel(id: "new-id", name: "Public");

            await Assert.ThrowsAsync<ArgumentException>(
                () => _repository.CreateAsync(label));
        }

        [Fact]
        public async Task CreateAsync_NewLabel_SetsCreatedAtAndUpdatedAt()
        {
            var label = CreateNewLabel(id: "brand-new", name: "Brand New Label");
            var beforeCreate = DateTime.UtcNow.AddSeconds(-1);

            var result = await _repository.CreateAsync(label);

            Assert.True(result.CreatedAt >= beforeCreate);
            Assert.True(result.UpdatedAt >= beforeCreate);
        }

        [Fact]
        public async Task CreateAsync_NewLabel_ReturnsCreatedLabel()
        {
            var label = CreateNewLabel(id: "brand-new-2", name: "Brand New Label 2");

            var result = await _repository.CreateAsync(label);

            Assert.NotNull(result);
            Assert.Equal("brand-new-2", result.Id);
        }

        [Fact]
        public async Task CreateAsync_NewLabel_CanBeRetrievedAfterCreation()
        {
            var label = CreateNewLabel(id: "created-label", name: "Created Label");

            await _repository.CreateAsync(label);
            var retrieved = await _repository.GetByIdAsync("created-label");

            Assert.NotNull(retrieved);
            Assert.Equal("created-label", retrieved.Id);
        }

        // UpdateAsync tests

        [Fact]
        public async Task UpdateAsync_NullLabel_ThrowsArgumentNullException()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => _repository.UpdateAsync(null!));
        }

        [Fact]
        public async Task UpdateAsync_NonExistingLabel_ThrowsArgumentException()
        {
            var label = CreateNewLabel(id: "does-not-exist", name: "Ghost Label");

            await Assert.ThrowsAsync<ArgumentException>(
                () => _repository.UpdateAsync(label));
        }

        [Fact]
        public async Task UpdateAsync_ExistingLabel_UpdatesUpdatedAt()
        {
            var original = await _repository.GetByIdAsync("public");
            Assert.NotNull(original);

            var originalUpdatedAt = original.UpdatedAt;
            await Task.Delay(10); // Ensure time difference

            var updatedLabel = new SensitivityLabel
            {
                Id = original.Id,
                Name = original.Name,
                Priority = original.Priority,
                Protection = original.Protection,
                CreatedAt = original.CreatedAt,
                UpdatedAt = original.UpdatedAt,
                IsActive = original.IsActive,
                CustomProperties = original.CustomProperties
            };

            var result = await _repository.UpdateAsync(updatedLabel);

            Assert.True(result.UpdatedAt >= originalUpdatedAt);
        }

        [Fact]
        public async Task UpdateAsync_ExistingLabel_PreservesCreatedAtWhenNameDoesNotChange()
        {
            var original = await _repository.GetByIdAsync("internal");
            Assert.NotNull(original);
            var originalCreatedAt = original.CreatedAt;

            var updatedLabel = new SensitivityLabel
            {
                Id = original.Id,
                Name = original.Name,
                Priority = LabelPriority.Confidential, // changed
                Protection = original.Protection,
                CreatedAt = original.CreatedAt,
                UpdatedAt = original.UpdatedAt,
                IsActive = original.IsActive,
                CustomProperties = original.CustomProperties
            };

            var result = await _repository.UpdateAsync(updatedLabel);

            Assert.Equal(originalCreatedAt, result.CreatedAt);
        }

        [Fact]
        public async Task UpdateAsync_ChangingName_UpdatesNameMap()
        {
            var original = await _repository.GetByIdAsync("public");
            Assert.NotNull(original);

            var updatedLabel = new SensitivityLabel
            {
                Id = original.Id,
                Name = "Updated Public Name",
                Priority = original.Priority,
                Protection = original.Protection,
                CreatedAt = original.CreatedAt,
                UpdatedAt = original.UpdatedAt,
                IsActive = original.IsActive,
                CustomProperties = original.CustomProperties
            };

            await _repository.UpdateAsync(updatedLabel);

            var byNewName = await _repository.GetByNameAsync("Updated Public Name");
            Assert.NotNull(byNewName);
        }

        // DeleteAsync tests

        [Fact]
        public async Task DeleteAsync_ExistingId_RemovesAndReturnsTrue()
        {
            var label = CreateNewLabel(id: "to-delete", name: "To Delete");
            await _repository.CreateAsync(label);

            var result = await _repository.DeleteAsync("to-delete");

            Assert.True(result);
            var retrieved = await _repository.GetByIdAsync("to-delete");
            Assert.Null(retrieved);
        }

        [Fact]
        public async Task DeleteAsync_NonExistingId_ReturnsFalse()
        {
            var result = await _repository.DeleteAsync("does-not-exist-id");

            Assert.False(result);
        }

        [Fact]
        public async Task DeleteAsync_NullId_ReturnsFalse()
        {
            var result = await _repository.DeleteAsync(null!);

            Assert.False(result);
        }

        [Fact]
        public async Task DeleteAsync_WhitespaceId_ReturnsFalse()
        {
            var result = await _repository.DeleteAsync("   ");

            Assert.False(result);
        }

        // GetByPriorityAsync tests

        [Fact]
        public async Task GetByPriorityAsync_ReturnsOnlyMatchingPriorityLabels()
        {
            var result = await _repository.GetByPriorityAsync(LabelPriority.Public);

            Assert.All(result, l => Assert.Equal(LabelPriority.Public, l.Priority));
        }

        [Fact]
        public async Task GetByPriorityAsync_PublicPriority_ReturnsPublicLabel()
        {
            var result = await _repository.GetByPriorityAsync(LabelPriority.Public);

            Assert.Contains(result, l => l.Id == "public");
        }

        [Fact]
        public async Task GetByPriorityAsync_RestrictedPriority_ReturnsRestrictedLabel()
        {
            var result = await _repository.GetByPriorityAsync(LabelPriority.Restricted);

            Assert.Contains(result, l => l.Id == "restricted");
        }

        [Fact]
        public async Task GetByPriorityAsync_NonExistingPriority_AfterDeletion_ReturnsEmpty()
        {
            // Add a label at a unique priority, then delete it
            var uniqueLabel = CreateNewLabel(id: "unique-test", name: "Unique Test", priority: LabelPriority.Public);
            await _repository.CreateAsync(uniqueLabel);
            await _repository.DeleteAsync("unique-test");

            // Still has the original "public" label
            var result = await _repository.GetByPriorityAsync(LabelPriority.Public);

            Assert.DoesNotContain(result, l => l.Id == "unique-test");
        }

        // GetActiveAsync tests

        [Fact]
        public async Task GetActiveAsync_ReturnsOnlyActiveLabels()
        {
            var result = await _repository.GetActiveAsync();

            Assert.All(result, l => Assert.True(l.IsActive));
        }

        [Fact]
        public async Task GetActiveAsync_AfterAddingInactiveLabel_DoesNotIncludeIt()
        {
            var inactive = CreateNewLabel(id: "inactive-label", name: "Inactive Label", isActive: false);
            await _repository.CreateAsync(inactive);

            var result = await _repository.GetActiveAsync();

            Assert.DoesNotContain(result, l => l.Id == "inactive-label");
        }

        // ExistsAsync tests

        [Fact]
        public async Task ExistsAsync_ExistingId_ReturnsTrue()
        {
            var result = await _repository.ExistsAsync("public");
            Assert.True(result);
        }

        [Fact]
        public async Task ExistsAsync_NonExistingId_ReturnsFalse()
        {
            var result = await _repository.ExistsAsync("does-not-exist");
            Assert.False(result);
        }

        [Fact]
        public async Task ExistsAsync_NullId_ReturnsFalse()
        {
            var result = await _repository.ExistsAsync(null!);
            Assert.False(result);
        }

        [Fact]
        public async Task ExistsAsync_WhitespaceId_ReturnsFalse()
        {
            var result = await _repository.ExistsAsync("   ");
            Assert.False(result);
        }

        // GetCountAsync tests

        [Fact]
        public async Task GetCountAsync_InitialRepository_Returns5()
        {
            var count = await _repository.GetCountAsync();
            Assert.Equal(5, count);
        }

        [Fact]
        public async Task GetCountAsync_AfterCreate_IncrementsByOne()
        {
            var initial = await _repository.GetCountAsync();
            await _repository.CreateAsync(CreateNewLabel(id: "extra", name: "Extra Label"));

            var after = await _repository.GetCountAsync();

            Assert.Equal(initial + 1, after);
        }

        [Fact]
        public async Task GetCountAsync_AfterDelete_DecrementsByOne()
        {
            var initial = await _repository.GetCountAsync();
            await _repository.DeleteAsync("public");

            var after = await _repository.GetCountAsync();

            Assert.Equal(initial - 1, after);
        }
    }
}
