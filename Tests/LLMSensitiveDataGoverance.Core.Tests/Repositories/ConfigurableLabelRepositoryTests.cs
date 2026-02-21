using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LLMSensitiveDataGoverance.Core.Interfaces;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Repositories;
using Moq;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Repositories
{
    public class ConfigurableLabelRepositoryTests
    {
        private readonly Mock<ILabelRepository> _mockUnderlying;

        public ConfigurableLabelRepositoryTests()
        {
            _mockUnderlying = new Mock<ILabelRepository>();
        }

        private static SensitivityLabel CreateValidLabel(
            string id = "test-label",
            string name = "Test Label",
            LabelPriority priority = LabelPriority.Internal) =>
            new SensitivityLabel
            {
                Id = id,
                Name = name,
                Priority = priority,
                Protection = new ProtectionSettings(),
                CreatedAt = DateTime.UtcNow.AddDays(-1),
                UpdatedAt = DateTime.UtcNow,
                IsActive = true,
                CustomProperties = new Dictionary<string, string>()
            };

        // GetByIdAsync with caching enabled

        [Fact]
        public async Task GetByIdAsync_CachingEnabled_SecondCallReturnsCachedUnderlyingCalledOnce()
        {
            var label = CreateValidLabel(id: "label-1");
            _mockUnderlying
                .Setup(r => r.GetByIdAsync("label-1"))
                .ReturnsAsync(label);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            var first = await repo.GetByIdAsync("label-1");
            var second = await repo.GetByIdAsync("label-1");

            Assert.NotNull(first);
            Assert.NotNull(second);
            Assert.Equal("label-1", first.Id);
            Assert.Equal("label-1", second.Id);
            _mockUnderlying.Verify(r => r.GetByIdAsync("label-1"), Times.Once);
        }

        [Fact]
        public async Task GetByIdAsync_CachingEnabled_NullResultIsNotCached()
        {
            _mockUnderlying
                .Setup(r => r.GetByIdAsync("missing"))
                .ReturnsAsync((SensitivityLabel?)null);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            var first = await repo.GetByIdAsync("missing");
            var second = await repo.GetByIdAsync("missing");

            Assert.Null(first);
            Assert.Null(second);
            _mockUnderlying.Verify(r => r.GetByIdAsync("missing"), Times.Exactly(2));
        }

        // GetByIdAsync with caching disabled

        [Fact]
        public async Task GetByIdAsync_CachingDisabled_EachCallHitsUnderlying()
        {
            var label = CreateValidLabel(id: "label-2");
            _mockUnderlying
                .Setup(r => r.GetByIdAsync("label-2"))
                .ReturnsAsync(label);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: false);

            await repo.GetByIdAsync("label-2");
            await repo.GetByIdAsync("label-2");
            await repo.GetByIdAsync("label-2");

            _mockUnderlying.Verify(r => r.GetByIdAsync("label-2"), Times.Exactly(3));
        }

        [Fact]
        public async Task GetByIdAsync_NullOrWhitespaceId_ReturnsNull()
        {
            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            var resultNull = await repo.GetByIdAsync(null!);
            var resultWhitespace = await repo.GetByIdAsync("   ");

            Assert.Null(resultNull);
            Assert.Null(resultWhitespace);
            _mockUnderlying.Verify(r => r.GetByIdAsync(It.IsAny<string>()), Times.Never);
        }

        // GetByNameAsync with caching

        [Fact]
        public async Task GetByNameAsync_CachingEnabled_SecondCallReturnsCachedUnderlyingCalledOnce()
        {
            var label = CreateValidLabel(id: "label-3", name: "Test Label Three");
            _mockUnderlying
                .Setup(r => r.GetByNameAsync("Test Label Three"))
                .ReturnsAsync(label);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            var first = await repo.GetByNameAsync("Test Label Three");
            // Second call: label is now in cache by id; name scan over cache values finds it
            var second = await repo.GetByNameAsync("Test Label Three");

            Assert.NotNull(first);
            Assert.NotNull(second);
            _mockUnderlying.Verify(r => r.GetByNameAsync("Test Label Three"), Times.Once);
        }

        [Fact]
        public async Task GetByNameAsync_CachingDisabled_EachCallHitsUnderlying()
        {
            var label = CreateValidLabel(id: "label-4", name: "Test Label Four");
            _mockUnderlying
                .Setup(r => r.GetByNameAsync("Test Label Four"))
                .ReturnsAsync(label);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: false);

            await repo.GetByNameAsync("Test Label Four");
            await repo.GetByNameAsync("Test Label Four");

            _mockUnderlying.Verify(r => r.GetByNameAsync("Test Label Four"), Times.Exactly(2));
        }

        // GetAllAsync populates cache

        [Fact]
        public async Task GetAllAsync_CachingEnabled_PopulatesCacheSoSubsequentGetByIdHitsCache()
        {
            var label = CreateValidLabel(id: "label-5", name: "Label Five");
            _mockUnderlying
                .Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<SensitivityLabel> { label });

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            await repo.GetAllAsync();
            await repo.GetByIdAsync("label-5");

            _mockUnderlying.Verify(r => r.GetByIdAsync("label-5"), Times.Never);
        }

        [Fact]
        public async Task GetAllAsync_Always_DelegatesToUnderlying()
        {
            _mockUnderlying
                .Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<SensitivityLabel>());

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            await repo.GetAllAsync();

            _mockUnderlying.Verify(r => r.GetAllAsync(), Times.Once);
        }

        // CreateAsync updates cache

        [Fact]
        public async Task CreateAsync_CachingEnabled_AddsCreatedLabelToCacheAndUnderlyingCalledOnce()
        {
            var label = CreateValidLabel(id: "new-label", name: "New Label");
            _mockUnderlying
                .Setup(r => r.CreateAsync(label))
                .ReturnsAsync(label);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            await repo.CreateAsync(label);
            await repo.GetByIdAsync("new-label");

            _mockUnderlying.Verify(r => r.GetByIdAsync("new-label"), Times.Never);
        }

        [Fact]
        public async Task CreateAsync_DelegatesToUnderlying()
        {
            var label = CreateValidLabel(id: "create-test", name: "Create Test");
            _mockUnderlying
                .Setup(r => r.CreateAsync(label))
                .ReturnsAsync(label);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: false);

            await repo.CreateAsync(label);

            _mockUnderlying.Verify(r => r.CreateAsync(label), Times.Once);
        }

        // UpdateAsync updates cache

        [Fact]
        public async Task UpdateAsync_CachingEnabled_UpdatesCache()
        {
            var originalLabel = CreateValidLabel(id: "upd-label", name: "Original Name");
            var updatedLabel = CreateValidLabel(id: "upd-label", name: "Updated Name");

            _mockUnderlying
                .Setup(r => r.GetByIdAsync("upd-label"))
                .ReturnsAsync(originalLabel);
            _mockUnderlying
                .Setup(r => r.UpdateAsync(updatedLabel))
                .ReturnsAsync(updatedLabel);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            // Warm up cache
            await repo.GetByIdAsync("upd-label");

            // Update
            await repo.UpdateAsync(updatedLabel);

            // Subsequent read should use updated cached value
            var result = await repo.GetByIdAsync("upd-label");

            Assert.Equal("Updated Name", result!.Name);
            // GetByIdAsync on underlying called exactly once (for the warm up)
            _mockUnderlying.Verify(r => r.GetByIdAsync("upd-label"), Times.Once);
        }

        [Fact]
        public async Task UpdateAsync_DelegatesToUnderlying()
        {
            var label = CreateValidLabel(id: "upd-test", name: "Update Test");
            _mockUnderlying
                .Setup(r => r.UpdateAsync(label))
                .ReturnsAsync(label);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: false);

            await repo.UpdateAsync(label);

            _mockUnderlying.Verify(r => r.UpdateAsync(label), Times.Once);
        }

        // DeleteAsync removes from cache

        [Fact]
        public async Task DeleteAsync_CachingEnabled_RemovesFromCache()
        {
            var label = CreateValidLabel(id: "del-label", name: "Delete Label");

            _mockUnderlying
                .Setup(r => r.GetByIdAsync("del-label"))
                .ReturnsAsync(label);
            _mockUnderlying
                .Setup(r => r.DeleteAsync("del-label"))
                .ReturnsAsync(true);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            // Warm up cache
            await repo.GetByIdAsync("del-label");

            // Delete
            var deleted = await repo.DeleteAsync("del-label");

            // After deletion, GetByIdAsync should call underlying again (cache miss)
            _mockUnderlying
                .Setup(r => r.GetByIdAsync("del-label"))
                .ReturnsAsync((SensitivityLabel?)null);

            var result = await repo.GetByIdAsync("del-label");

            Assert.True(deleted);
            Assert.Null(result);
            // Underlying GetByIdAsync called twice: warm up + after delete
            _mockUnderlying.Verify(r => r.GetByIdAsync("del-label"), Times.Exactly(2));
        }

        [Fact]
        public async Task DeleteAsync_WhenUnderlyingReturnsFalse_DoesNotAffectCache()
        {
            var label = CreateValidLabel(id: "kept-label", name: "Kept Label");

            _mockUnderlying
                .Setup(r => r.GetByIdAsync("kept-label"))
                .ReturnsAsync(label);
            _mockUnderlying
                .Setup(r => r.DeleteAsync("kept-label"))
                .ReturnsAsync(false);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            // Warm up cache
            await repo.GetByIdAsync("kept-label");

            // Delete returns false
            var deleted = await repo.DeleteAsync("kept-label");

            // Cache should still have the label
            var result = await repo.GetByIdAsync("kept-label");

            Assert.False(deleted);
            Assert.NotNull(result);
            // GetByIdAsync on underlying called only once (warm up)
            _mockUnderlying.Verify(r => r.GetByIdAsync("kept-label"), Times.Once);
        }

        // Delegation tests for methods that always delegate

        [Fact]
        public async Task GetByPriorityAsync_DelegatesToUnderlying()
        {
            _mockUnderlying
                .Setup(r => r.GetByPriorityAsync(LabelPriority.Restricted))
                .ReturnsAsync(new List<SensitivityLabel>());

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            await repo.GetByPriorityAsync(LabelPriority.Restricted);

            _mockUnderlying.Verify(r => r.GetByPriorityAsync(LabelPriority.Restricted), Times.Once);
        }

        [Fact]
        public async Task GetActiveAsync_DelegatesToUnderlying()
        {
            _mockUnderlying
                .Setup(r => r.GetActiveAsync())
                .ReturnsAsync(new List<SensitivityLabel>());

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            await repo.GetActiveAsync();

            _mockUnderlying.Verify(r => r.GetActiveAsync(), Times.Once);
        }

        [Fact]
        public async Task ExistsAsync_DelegatesToUnderlying()
        {
            _mockUnderlying
                .Setup(r => r.ExistsAsync("some-id"))
                .ReturnsAsync(true);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            var result = await repo.ExistsAsync("some-id");

            Assert.True(result);
            _mockUnderlying.Verify(r => r.ExistsAsync("some-id"), Times.Once);
        }

        [Fact]
        public async Task GetCountAsync_DelegatesToUnderlying()
        {
            _mockUnderlying
                .Setup(r => r.GetCountAsync())
                .ReturnsAsync(42);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            var count = await repo.GetCountAsync();

            Assert.Equal(42, count);
            _mockUnderlying.Verify(r => r.GetCountAsync(), Times.Once);
        }

        // ClearCache tests

        [Fact]
        public async Task ClearCache_CachingEnabled_SubsequentGetByIdCallsUnderlying()
        {
            var label = CreateValidLabel(id: "cached-label", name: "Cached Label");

            _mockUnderlying
                .Setup(r => r.GetByIdAsync("cached-label"))
                .ReturnsAsync(label);

            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true);

            // Warm up cache
            await repo.GetByIdAsync("cached-label");

            // Clear cache
            repo.ClearCache();

            // Should call underlying again
            await repo.GetByIdAsync("cached-label");

            _mockUnderlying.Verify(r => r.GetByIdAsync("cached-label"), Times.Exactly(2));
        }

        [Fact]
        public async Task ClearCache_CachingDisabled_DoesNotThrow()
        {
            var repo = new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: false);

            // Should not throw
            var exception = Record.Exception(() => repo.ClearCache());
            Assert.Null(exception);
        }

        // Constructor validation

        [Fact]
        public void Constructor_NullUnderlying_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(
                () => new ConfigurableLabelRepository(null!));
        }

        [Fact]
        public void Constructor_ValidParameters_DoesNotThrow()
        {
            var exception = Record.Exception(
                () => new ConfigurableLabelRepository(_mockUnderlying.Object, enableCaching: true));
            Assert.Null(exception);
        }
    }
}
