using AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Model;

namespace BirthdayApp.AutoMapper
{
    public class AutoMapperProfile : Profile
    {
        /// <summary>
        /// Key for the id of the user who is looking. Pass it when mapping to FriendWishDTO or FriendRequestDTO:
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
            CreateMap<UpdateProfileDTO, ApplicationUser>(MemberList.Source);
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
                    IsBookedBy(src, context)))
                .ForMember(dest => dest.UpdatedAfterYouBooked, opt => opt.MapFrom((src, _, _, context) =>
                    IsBookedBy(src, context) && UpdatedAfterBooking(src)));
            CreateMap<WishItem, MyWishDTO>();
            CreateMap<ApplicationUser, MeDTO>();
            // Owner must be loaded (Include) before mapping.
            CreateMap<WishItem, MyBookingDTO>()
                .ForMember(dest => dest.WishId, opt => opt.MapFrom(src => src.Id))
                .ForMember(dest => dest.OwnerName, opt => opt.MapFrom(src => src.Owner!.FullName))
                .ForMember(dest => dest.OwnerBirthDate, opt => opt.MapFrom(src => src.Owner!.BirthDate))
                .ForMember(dest => dest.RemovedByOwner, opt => opt.MapFrom(src => src.DeletedAt != null))
                .ForMember(dest => dest.UpdatedAfterYouBooked, opt => opt.MapFrom(src => UpdatedAfterBooking(src)));
            CreateMap<ApplicationUser, FriendDTO>();
            // The relationship comes from the friendships, so UserSearchService sets those two fields.
            CreateMap<ApplicationUser, UserSearchResultDTO>()
                .ForMember(dest => dest.Relationship, opt => opt.Ignore())
                .ForMember(dest => dest.RequestId, opt => opt.Ignore());
            // Only friends with a birthday are mapped; BirthdayService sets the three computed fields.
            CreateMap<ApplicationUser, UpcomingBirthdayDTO>()
                .ForMember(dest => dest.UserId, opt => opt.MapFrom(src => src.Id))
                .ForMember(dest => dest.NextBirthday, opt => opt.Ignore())
                .ForMember(dest => dest.DaysUntil, opt => opt.Ignore())
                .ForMember(dest => dest.TurningAge, opt => opt.Ignore());
            // Requester and Receiver must be loaded; pass the viewer like for FriendWishDTO.
            CreateMap<Friendship, FriendRequestDTO>()
                .ForMember(dest => dest.RequestId, opt => opt.MapFrom(src => src.Id))
                .ForMember(dest => dest.UserId, opt => opt.MapFrom((src, _, _, context) => OtherUser(src, context).Id))
                .ForMember(dest => dest.FirstName, opt => opt.MapFrom((src, _, _, context) => OtherUser(src, context).FirstName))
                .ForMember(dest => dest.LastName, opt => opt.MapFrom((src, _, _, context) => OtherUser(src, context).LastName))
                .ForMember(dest => dest.SentAt, opt => opt.MapFrom(src => src.CreatedAt));
        }

        // The side of the friendship that is not the viewer.
        private static ApplicationUser OtherUser(Friendship friendship, ResolutionContext context) =>
            friendship.RequesterId == (string)context.Items[ViewerId] ? friendship.Receiver : friendship.Requester;

        private static bool IsBookedBy(WishItem wish, ResolutionContext context) =>
            wish.BookedByUser != null && wish.BookedByUser == (string)context.Items[ViewerId];

        // Comparing two nullable dates is false when either is null (never edited, or not booked).
        private static bool UpdatedAfterBooking(WishItem wish) => wish.UpdatedAt > wish.BookedAt;
    }
}
