using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using OrderFlow.SharedInfrastructure.ExceptionHandling;

namespace OrderFlow.Products.Domain
{
    [Table("Catalog")]
    public class Product
    {

        private Product() { }

        [Key]
        public Guid ProductId { get; private set; }

        [Required]
        [MaxLength(50)]
        public required string Item { get; set; }

        [Required]  
        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitPrice { get; set; }

        public static Product Create(string item, decimal unitPrice)
        {
            if (string.IsNullOrWhiteSpace(item)) throw new DomainValidationException("Item cannot be blank.");
            if (unitPrice <= 0) throw new DomainValidationException("Unit Price must be positive.");

            return new Product
            {
                ProductId = Guid.NewGuid(),
                Item = item,
                UnitPrice = unitPrice

            };
        }
    }
}
