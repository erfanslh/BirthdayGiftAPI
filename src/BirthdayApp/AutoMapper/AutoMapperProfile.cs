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
            CreateMap<AddWishItemDTO, WishItem>(MemberList.Source);
            CreateMap<UpdateWishItemDTO, WishItem>(MemberList.Source);
            CreateMap<UpdateWishItemDTO, WishItemDTO>(MemberList.Source);

            // Entity -> response DTO maps are validated against the response (every field filled).
            CreateMap<WishItem, WishItemDTO>();
            CreateMap<Friendship, FriendshipDTO>()
                .ForMember(dest => dest.RequesterName, option => option.MapFrom(x => x.Requester.Name))
                .ForMember(dest => dest.ReceiverName, option => option.MapFrom(x => x.Receiver.Name));
        }
    }
}
