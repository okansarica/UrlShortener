namespace Src.UrlShortener.Entities;

using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

public class Customer
{
	[BsonId]
	[BsonRepresentation(BsonType.ObjectId)]
	public string Id { get; set; } = null!;
    
	public string Name { get; set; } = null!;
	public string Email { get; set; } = null!;
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
