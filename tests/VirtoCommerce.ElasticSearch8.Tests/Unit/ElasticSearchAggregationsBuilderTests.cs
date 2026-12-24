using Elastic.Clients.Elasticsearch.Mapping;
using FluentAssertions;
using VirtoCommerce.ElasticSearch8.Data.Services;
using VirtoCommerce.SearchModule.Core.Model;
using Xunit;

namespace VirtoCommerce.ElasticSearch8.Tests.Unit
{
    [Trait("Category", "Unit")]
    public class ElasticSearchAggregationsBuilderTests
    {
        private static ElasticSearchAggregationsBuilder Target => new(new ElasticSearchFiltersBuilder());

        [Fact]
        public void TermAggregation_NullValues_ShouldBeDropped()
        {
            // Arrange
            var aggregation = new TermAggregationRequest
            {
                Id = "color",
                FieldName = "color",
                Values = [null, "a"]
            };

            // Act
            var result = Target.GetAggregations([aggregation], new Properties());

            // Assert
            var include = result["color"].Terms.Include;
            include.Values.Should().Equal("a");
        }

        [Fact]
        public void TermAggregation_OnlyNullValues_ShouldBeSkipped()
        {
            // Arrange
            var aggregation = new TermAggregationRequest
            {
                Id = "color",
                FieldName = "color",
                Values = [null]
            };

            // Act
            var result = Target.GetAggregations([aggregation], new Properties());

            // Assert
            // An empty "include" returns every value of a numeric, boolean or date field.
            result.Should().NotContainKey("color");
        }
    }
}
