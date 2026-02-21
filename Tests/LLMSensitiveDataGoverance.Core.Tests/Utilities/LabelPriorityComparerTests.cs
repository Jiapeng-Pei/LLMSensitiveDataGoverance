using System.Collections.Generic;
using LLMSensitiveDataGoverance.Core.Models;
using LLMSensitiveDataGoverance.Core.Utilities;
using Xunit;

namespace LLMSensitiveDataGoverance.Core.Tests.Utilities
{
    public class LabelPriorityComparerTests
    {
        private readonly LabelPriorityComparer _comparer;

        public LabelPriorityComparerTests()
        {
            _comparer = new LabelPriorityComparer();
        }

        // Compare tests

        [Theory]
        [InlineData(LabelPriority.Public, LabelPriority.Public)]
        [InlineData(LabelPriority.Internal, LabelPriority.Internal)]
        [InlineData(LabelPriority.Confidential, LabelPriority.Confidential)]
        [InlineData(LabelPriority.HighlyConfidential, LabelPriority.HighlyConfidential)]
        [InlineData(LabelPriority.Restricted, LabelPriority.Restricted)]
        public void Compare_SamePriority_ReturnsZero(LabelPriority priority, LabelPriority same)
        {
            var result = _comparer.Compare(priority, same);
            Assert.Equal(0, result);
        }

        [Theory]
        [InlineData(LabelPriority.Internal, LabelPriority.Public)]
        [InlineData(LabelPriority.Confidential, LabelPriority.Internal)]
        [InlineData(LabelPriority.HighlyConfidential, LabelPriority.Confidential)]
        [InlineData(LabelPriority.Restricted, LabelPriority.HighlyConfidential)]
        [InlineData(LabelPriority.Restricted, LabelPriority.Public)]
        public void Compare_HigherFirstPriority_ReturnsPositive(LabelPriority higher, LabelPriority lower)
        {
            var result = _comparer.Compare(higher, lower);
            Assert.True(result > 0);
        }

        [Theory]
        [InlineData(LabelPriority.Public, LabelPriority.Internal)]
        [InlineData(LabelPriority.Internal, LabelPriority.Confidential)]
        [InlineData(LabelPriority.Confidential, LabelPriority.HighlyConfidential)]
        [InlineData(LabelPriority.HighlyConfidential, LabelPriority.Restricted)]
        [InlineData(LabelPriority.Public, LabelPriority.Restricted)]
        public void Compare_LowerFirstPriority_ReturnsNegative(LabelPriority lower, LabelPriority higher)
        {
            var result = _comparer.Compare(lower, higher);
            Assert.True(result < 0);
        }

        // IsHigherPriority tests

        [Theory]
        [InlineData(LabelPriority.Internal, LabelPriority.Public)]
        [InlineData(LabelPriority.Confidential, LabelPriority.Internal)]
        [InlineData(LabelPriority.HighlyConfidential, LabelPriority.Confidential)]
        [InlineData(LabelPriority.Restricted, LabelPriority.HighlyConfidential)]
        public void IsHigherPriority_FirstIsHigher_ReturnsTrue(LabelPriority higher, LabelPriority lower)
        {
            var result = _comparer.IsHigherPriority(higher, lower);
            Assert.True(result);
        }

        [Theory]
        [InlineData(LabelPriority.Public, LabelPriority.Public)]
        [InlineData(LabelPriority.Internal, LabelPriority.Internal)]
        [InlineData(LabelPriority.Restricted, LabelPriority.Restricted)]
        public void IsHigherPriority_EqualPriorities_ReturnsFalse(LabelPriority p1, LabelPriority p2)
        {
            var result = _comparer.IsHigherPriority(p1, p2);
            Assert.False(result);
        }

        [Theory]
        [InlineData(LabelPriority.Public, LabelPriority.Internal)]
        [InlineData(LabelPriority.Internal, LabelPriority.Confidential)]
        [InlineData(LabelPriority.Confidential, LabelPriority.HighlyConfidential)]
        [InlineData(LabelPriority.HighlyConfidential, LabelPriority.Restricted)]
        public void IsHigherPriority_FirstIsLower_ReturnsFalse(LabelPriority lower, LabelPriority higher)
        {
            var result = _comparer.IsHigherPriority(lower, higher);
            Assert.False(result);
        }

        // GetMaxPriority tests

        [Fact]
        public void GetMaxPriority_EmptyCollection_ReturnsPublic()
        {
            var result = _comparer.GetMaxPriority(new List<LabelPriority>());
            Assert.Equal(LabelPriority.Public, result);
        }

        [Fact]
        public void GetMaxPriority_SingleElement_ReturnsThatElement()
        {
            var result = _comparer.GetMaxPriority(new List<LabelPriority> { LabelPriority.Confidential });
            Assert.Equal(LabelPriority.Confidential, result);
        }

        [Fact]
        public void GetMaxPriority_MixedPriorities_ReturnsRestricted()
        {
            var priorities = new List<LabelPriority>
            {
                LabelPriority.Public,
                LabelPriority.Internal,
                LabelPriority.Restricted,
                LabelPriority.Confidential,
                LabelPriority.HighlyConfidential
            };

            var result = _comparer.GetMaxPriority(priorities);

            Assert.Equal(LabelPriority.Restricted, result);
        }

        [Fact]
        public void GetMaxPriority_AllPublic_ReturnsPublic()
        {
            var priorities = new List<LabelPriority>
            {
                LabelPriority.Public,
                LabelPriority.Public,
                LabelPriority.Public
            };

            var result = _comparer.GetMaxPriority(priorities);

            Assert.Equal(LabelPriority.Public, result);
        }

        [Fact]
        public void GetMaxPriority_HighlyConfidentialAndInternal_ReturnsHighlyConfidential()
        {
            var priorities = new List<LabelPriority>
            {
                LabelPriority.Internal,
                LabelPriority.HighlyConfidential
            };

            var result = _comparer.GetMaxPriority(priorities);

            Assert.Equal(LabelPriority.HighlyConfidential, result);
        }

        // IComparer usage - sorting

        [Fact]
        public void Comparer_UsedForSorting_SortsInAscendingOrder()
        {
            var priorities = new List<LabelPriority>
            {
                LabelPriority.Restricted,
                LabelPriority.Public,
                LabelPriority.Confidential,
                LabelPriority.Internal,
                LabelPriority.HighlyConfidential
            };

            priorities.Sort(_comparer);

            Assert.Equal(LabelPriority.Public, priorities[0]);
            Assert.Equal(LabelPriority.Internal, priorities[1]);
            Assert.Equal(LabelPriority.Confidential, priorities[2]);
            Assert.Equal(LabelPriority.HighlyConfidential, priorities[3]);
            Assert.Equal(LabelPriority.Restricted, priorities[4]);
        }
    }
}
