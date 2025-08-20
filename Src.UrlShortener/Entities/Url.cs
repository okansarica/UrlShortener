namespace Src.UrlShortener.Entities;

using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

public class Url
{
	[BsonId]
	[BsonRepresentation(BsonType.ObjectId)]
	public string Id { get; set; } = null!;
    
	public string CustomerId { get; set; } = null!;
    
	public string DefaultUrl { get; set; } = null!;
	public string? AndroidUrl { get; set; }
	public string? IosUrl { get; set; }
    
	public string ShortCode { get; set; } = null!;
	public string? Description { get; set; }
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
	public bool IsActive { get; set; } = true;
}
