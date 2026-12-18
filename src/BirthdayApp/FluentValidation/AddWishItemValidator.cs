using BirthdayApp.DTO;
using FluentValidation;

namespace BirthdayApp.FluentValidation
{
    public class AddWishItemValidator : AbstractValidator<AddWishItemDTO>
    {
        public AddWishItemValidator()
        {
            RuleFor(x => x.Title).WishTitle();
            RuleFor(x => x.Description).WishDescription();
            RuleFor(x => x.Link).WishLink();
        }
    }
}
