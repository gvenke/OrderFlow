using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrderFlow.Inventory.Domain;

public class StockItem
{
    [Key]
    public Guid ProductId { get; private set; }
    public int AvailableQuantity { get; private set; }

    public StockItem(Guid productId, int availableQuantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(availableQuantity);
        ProductId = productId;
        AvailableQuantity = availableQuantity;
    }

    public void AddStock(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        AvailableQuantity = checked(AvailableQuantity + quantity);
    }

    public bool TryReserve(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        if (AvailableQuantity < quantity)
            return false;

        AvailableQuantity -= quantity;
        return true;
    }

    public void Return(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        AddStock(quantity);
    }
}
