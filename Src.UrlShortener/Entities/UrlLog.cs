namespace Src.UrlShortener.Entities;

using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

public class UrlLog
{
	[BsonId]
	[BsonRepresentation(BsonType.ObjectId)]
	public string Id { get; set; } = null!; 
    
	public required string ShortCode { get; set; }
	public required string RedirectedUrl { get; set; } 
	public required string UrlId { get; set; } 
	public required string IpAddress { get; set; } 
	public required string UserAgent { get; set; }
	public DateTimeOffset StartTime { get; set; }
	public DateTimeOffset FinishTime { get; set; }
	
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
	
}
