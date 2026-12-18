using BirthdayApp.DTO;
using FluentValidation;

namespace BirthdayApp.FluentValidation
{
    public class UpdateWishItemValidator : AbstractValidator<UpdateWishItemDTO>
    {
        public UpdateWishItemValidator()
        {
            RuleFor(x => x.Title).WishTitle();
            RuleFor(x => x.Description).WishDescription();
            RuleFor(x => x.Link).WishLink();
        }
    }
}
