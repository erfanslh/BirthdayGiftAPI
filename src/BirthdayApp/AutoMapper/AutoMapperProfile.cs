using AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Model;

namespace BirthdayApp.AutoMapper
{
    public class AutoMapperProfile : Profile
    {
        /// <summary>
        /// Key for the id of the user who is looking at a wish. Pass it when mapping to FriendWishDTO:
        /// <c>_mapper.Map&lt;FriendWishDTO&gt;(wish, opt =&gt; opt.Items[ViewerId] = userId)</c>.
        /// </summary>
        public const string ViewerId = nameof(ViewerId);

        public AutoMapperProfile()
        {
            // Request DTO -> entity maps are validated against the request (MemberList.Source),
            // so every field the client sends must be mapped or explicitly skipped.
            CreateMap<RegisterDTO, ApplicationUser>(MemberList.Source)
                .ForMember(m => m.UserName, opt => opt.MapFrom(src => src.Email))
                .ForSourceMember(src => src.Password, opt => opt.DoNotValidate());
            // An empty link is stored as null, so "no link" has only one shape.
            // Booking fields are not in the request DTOs, so mapping can never change them.
            CreateMap<AddWishItemDTO, WishItem>(MemberList.Source)
                .ForMember(m => m.Link, opt => opt.MapFrom(src => string.IsNullOrEmpty(src.Link) ? null : src.Link))
                .ForSourceMember(src => src.Link, opt => opt.DoNotValidate()); // mapped by the MapFrom above
            CreateMap<UpdateWishItemDTO, WishItem>(MemberList.Source)
                .ForMember(m => m.Link, opt => opt.MapFrom(src => string.IsNullOrEmpty(src.Link) ? null : src.Link))
                .ForSourceMember(src => src.Link, opt => opt.DoNotValidate()); // mapped by the MapFrom above

            // Entity -> response DTO maps are validated against the response (every field filled).
            CreateMap<WishItem, FriendWishDTO>()
                .ForMember(dest => dest.BookedByMe, opt => opt.MapFrom((src, _, _, context) =>
                    src.BookedByUser != null && src.BookedByUser == (string)context.Items[ViewerId]));
            CreateMap<WishItem, MyWishDTO>();
            // Owner must be loaded (Include) before mapping.
            CreateMap<WishItem, MyBookingDTO>()
                .ForMember(dest => dest.WishId, opt => opt.MapFrom(src => src.Id))
                .ForMember(dest => dest.OwnerName, opt => opt.MapFrom(src => src.Owner!.Name))
                .ForMember(dest => dest.OwnerBirthDate, opt => opt.MapFrom(src => src.Owner!.BirthDate))
                .ForMember(dest => dest.RemovedByOwner, opt => opt.MapFrom(src => src.DeletedAt != null));
            CreateMap<Friendship, FriendshipDTO>()
                .ForMember(dest => dest.RequesterName, option => option.MapFrom(x => x.Requester.Name))
                .ForMember(dest => dest.ReceiverName, option => option.MapFrom(x => x.Receiver.Name));
        }
    }
}
