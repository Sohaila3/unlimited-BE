namespace ArtEva.DTOs.Pagination.Product
{
    public class ProductCardDto
    {
        public int ProductId { get; set; }
        public string Title { get; set; }
        public decimal Price { get; set; }
        public List<ProductImageDto> Images { get; set; } = new();

    }
}
