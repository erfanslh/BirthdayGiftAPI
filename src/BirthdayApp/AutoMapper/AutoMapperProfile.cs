using AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Model;

namespace BirthdayApp.AutoMapper
{
    public class AutoMapperProfile : Profile
    {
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
            CreateMap<WishItem, WishItemDTO>();
            CreateMap<WishItem, MyWishDTO>();
            CreateMap<Friendship, FriendshipDTO>()
                .ForMember(dest => dest.RequesterName, option => option.MapFrom(x => x.Requester.Name))
                .ForMember(dest => dest.ReceiverName, option => option.MapFrom(x => x.Receiver.Name));
        }
    }
}
