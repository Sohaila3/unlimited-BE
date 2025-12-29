using ArteEva.Models;
using ArteEva.Repositories;
using ArtEva.Services;
using ArtEva.DTOs.CartDTOs;
using ArtEva.DTOs.CartItem;
using ArtEva.Services.Interfaces;
using ArtEva.Repositories.Interfaces;
namespace ArtEva.Services.Implementation
{
    public class CartService : ICartService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly CartDomainService _domain;
        private readonly IProductService _productService;
        private readonly IConfiguration _config;

        public CartService(
         CartDomainService domain,
        IProductService productService, 
        IUnitOfWork unitOfWork,
        IConfiguration config)
        {
            _unitOfWork = unitOfWork;
            _domain = domain;
            _productService = productService;
            _config = config;
        }

        public async Task<CartResponseDto> GetCartAsync(int userId)
        {
            var cart = await _unitOfWork.CartRepository.GetOrCreateTrackedCartAsync(userId);
            return Map(cart, _config);
        }

        public async Task clear(int userId)
        {
            var cart = await _unitOfWork.CartRepository.GetOrCreateTrackedCartAsync(userId);
            foreach (var item in cart.CartItems.ToList())
            {
                _unitOfWork.CartItemRepository.Remove(item);
            }
            await _unitOfWork.SaveChangesAsync();
        }

        public async Task<CartItemDto> AddItemAsync(int userId, int productId, int quantity)
        {
            var product = await _productService.GetProductByIdAsync(productId);

            if (!product.IsPublished)
                throw new Exception("Product not available");

            var cart = await _unitOfWork.CartRepository.GetOrCreateTrackedCartAsync(userId);

            var item = _domain.AddItem(
             cart,
              productId,
              product.Title,
              product.Price,
                  quantity
                        );

            if (item.Id == 0)
            {
                await _unitOfWork.CartItemRepository.AddAsync(item);
            }

            await _unitOfWork.SaveChangesAsync();

            // Manually map image from product service result since item.Product might be null for new items
            var dto = MapItem(item, _config);
            if (product.Images != null && product.Images.Any())
            {
               var primary = product.Images.FirstOrDefault(x => x.IsPrimary) ?? product.Images.First();
               dto.ImageUrl = primary.Url; // URL already built in ProductService result? check ProductService
               // ProductService returns CreatedProductDto where Url is already built.
            }
            return dto;
        }

        public async Task<CartItemDto> UpdateItemAsync(int userId, int productId, int quantity)
        {
            if (quantity <= 0)
                throw new Exception("Quantity must be greater than zero");

            var cart = await _unitOfWork.CartRepository.GetOrCreateTrackedCartAsync(userId);

            var item = await _unitOfWork.CartItemRepository
                .GetTrackedItemByCartAndProductAsync(cart.Id, productId);

            if (item == null)
                throw new Exception("Item not found in cart");

            item.Quantity = quantity;
            item.TotalPrice = item.UnitPrice * quantity;
            item.UpdatedAt = DateTime.UtcNow;


            await _unitOfWork.CartItemRepository.UpdateAsync(item);

            await _unitOfWork.SaveChangesAsync();

            return MapItem(item, _config);
        }

        public async Task<CartItemDto> RemoveItemAsync(int userId, int productId)
        {
            var cart = await _unitOfWork.CartRepository.GetOrCreateTrackedCartAsync(userId);

            var item = _domain.RemoveItem(cart, productId);

            _unitOfWork.CartItemRepository.Remove(item);

            await _unitOfWork.SaveChangesAsync();

            // var refreshed = await _unitOfWork.CartRepository.GetOrCreateTrackedCartAsync(userId);
            return MapItem(item, _config);
        }

        private static CartItemDto MapItem(CartItem item, IConfiguration config)
        {
            var dto = new CartItemDto
            {
                Id = item.Id,
                CartId = item.CartId,
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                Quantity = item.Quantity,
                Price = item.UnitPrice,
                Subtotal = item.TotalPrice
            };

            if (item.Product != null && item.Product.ProductImages != null)
            {
                var img = item.Product.ProductImages.OrderBy(x => x.SortOrder).FirstOrDefault();
                if (img != null)
                {
                     dto.ImageUrl = BuildImageUrl(img.Url, config);
                }
            }

            return dto;
        }

        private static CartResponseDto Map(Cart cart, IConfiguration config)
        {
            return new CartResponseDto
            {
                CartId = cart.Id,
                UserId = cart.UserId,
                Items = cart.CartItems.Select(i => MapItem(i, config)).ToList(),
                ItemCount = cart.CartItems.Count,
                TotalAmount = cart.CartItems.Sum(i => i.TotalPrice)
            };
        }

        private static string? BuildImageUrl(string? fileName, IConfiguration config)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;
            if (fileName.StartsWith("http")) return fileName; // already full url?
            
            var baseUrl = config["UploadSettings:BaseUrl"];
            // Remove leading slash if present to avoid double slash if login desires, but usually fine
            return $"/uploads/products/{fileName}";
        }
    }
}
