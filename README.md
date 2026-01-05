# Caching Proxy Server

A high-performance HTTP caching proxy server built with C# and .NET 9.0 that forwards requests to an origin server and caches responses to improve performance and reduce load on backend servers.

## 📋 Table of Contents

1. [Why Build a Caching Proxy?](#why-build-a-caching-proxy)
2. [Project Structure](#project-structure)
3. [How It Works](#how-it-works)
4. [Usage](#usage)
5. [Architecture & Design Decisions](#architecture--design-decisions)
6. [Advantages](#advantages)

---

## 🎯 Why Build a Caching Proxy?

### Real-World Problems It Solves:

1. **Performance Optimization**: Reduces response time for repeated requests by serving cached data instead of making network calls
2. **Bandwidth Savings**: Reduces data transfer between clients and origin servers
3. **Load Reduction**: Protects origin servers from excessive traffic by serving cached responses
4. **Cost Efficiency**: Reduces API costs when dealing with paid third-party APIs
5. **Offline Resilience**: Can serve cached data even when origin server is temporarily unavailable

### Learning Benefits:

- Understanding HTTP protocol internals
- Learning about caching strategies and cache invalidation
- Practicing concurrent programming (handling multiple requests)
- Understanding proxy server architecture
- Learning about HTTP headers and their roles

---

## 📁 Project Structure

```
CachingProxy/
├── CachingProxy.csproj    # Project configuration file
├── Program.cs              # Main application code
└── README.md               # This documentation
```

### Key Components:

1. **Program.cs** - Contains all the logic:
   - `Main()` - Entry point, argument parsing
   - `ParseArguments()` - CLI argument parsing
   - `StartServer()` - HTTP server initialization
   - `HandleRequest()` - Request processing and caching logic
   - `CachedResponse` - Data structure for cached responses

---

## 🔧 How It Works

### Step-by-Step Flow:

#### 1. **Server Startup**
```
User runs: caching-proxy --port 3000 --origin http://dummyjson.com
```
- Parses command-line arguments
- Validates port and origin URL
- Starts HTTP listener on specified port
- Waits for incoming requests

#### 2. **Request Handling Flow**

```
Client Request → Proxy Server → Check Cache → [Cache Hit/Miss]
```

**Cache HIT (Response from Cache):**
```
1. Client sends request to http://localhost:3000/products
2. Proxy checks cache using key: "GET:/products"
3. Cache entry found → Return cached response
4. Add header: X-Cache: HIT
5. Send response to client
```

**Cache MISS (Forward to Origin):**
```
1. Client sends request to http://localhost:3000/products
2. Proxy checks cache → Not found
3. Forward request to http://dummyjson.com/products
4. Receive response from origin server
5. Cache the response with key: "GET:/products"
6. Add header: X-Cache: MISS
7. Send response to client
```

#### 3. **Caching Mechanism**

- **Cache Key**: `{HTTP_METHOD}:{PATH_AND_QUERY}`
  - Example: `GET:/products` or `POST:/users`
- **Storage**: In-memory `ConcurrentDictionary` for thread-safe access
- **Cache Entry Contains**:
  - Status code
  - Content type
  - Response headers
  - Response body (as bytes)
  - Timestamp

#### 4. **Cache Clearing**

```
User runs: caching-proxy --clear-cache
```
- Clears all cached entries
- Reports number of entries removed

---

## 🚀 Usage

### Starting the Server

```bash
# Build the project
dotnet build

# Run the caching proxy
dotnet run -- --port 3000 --origin http://dummyjson.com

# Or if published as executable:
caching-proxy --port 3000 --origin http://dummyjson.com
```

### Making Requests

```bash
# First request (Cache MISS)
curl http://localhost:3000/products

# Second request (Cache HIT - same URL)
curl http://localhost:3000/products

# Different endpoint (Cache MISS)
curl http://localhost:3000/users
```

### Checking Cache Status

The `X-Cache` header indicates cache status:
- `X-Cache: MISS` - Response came from origin server
- `X-Cache: HIT` - Response came from cache

```bash
curl -v http://localhost:3000/products
# Look for: X-Cache: HIT or X-Cache: MISS
```

### Clearing Cache

```bash
dotnet run -- --clear-cache
# Or: caching-proxy --clear-cache
```

---

## 🏗️ Architecture & Design Decisions

### 1. **ConcurrentDictionary for Thread Safety**

```csharp
private static readonly ConcurrentDictionary<string, CachedResponse> _cache = new();
```

**Why?**
- Multiple requests can be handled simultaneously
- `ConcurrentDictionary` ensures thread-safe operations
- No need for explicit locking mechanisms

### 2. **Async/Await Pattern**

```csharp
await HandleRequest(context, originUrl);
```

**Why?**
- Non-blocking I/O operations
- Can handle multiple concurrent requests efficiently
- Better resource utilization

### 3. **HTTP Method + Path as Cache Key**

```csharp
var cacheKey = $"{request.HttpMethod}:{request.Url?.PathAndQuery}";
```

**Why?**
- Different HTTP methods (GET, POST) can have different responses
- Query parameters are included to handle different requests
- Simple and effective key generation

### 4. **HttpListener vs HttpClient**

**HttpListener** (for receiving requests):
- Built-in .NET class for HTTP server functionality
- Lightweight and efficient
- Perfect for proxy servers

**HttpClient** (for forwarding requests):
- Modern async HTTP client
- Handles connection pooling
- Easy header manipulation

### 5. **Header Filtering**

Some headers are filtered when forwarding:
- `Host` - Must match origin server
- `Connection` - Connection management
- `Content-Length` - Recalculated automatically
- `Transfer-Encoding` - Handled by framework

---

## ✨ Advantages

### 1. **Performance Benefits**

| Metric | Without Cache | With Cache |
|--------|--------------|------------|
| Response Time | 200-500ms | 1-5ms |
| Network Calls | Every request | First request only |
| Server Load | High | Reduced |

### 2. **Cost Savings**

- **API Costs**: Reduce calls to paid APIs
- **Bandwidth**: Less data transfer
- **Infrastructure**: Lower server load = smaller servers needed

### 3. **Reliability**

- **Resilience**: Can serve cached data during origin server outages
- **Rate Limiting Protection**: Reduces risk of hitting API rate limits
- **Consistency**: Same response for same request during cache lifetime

### 4. **Scalability**

- **Horizontal Scaling**: Multiple proxy instances can share cache (with distributed cache)
- **Load Distribution**: Reduces load on origin servers
- **Geographic Distribution**: Cache closer to users reduces latency

### 5. **Development Benefits**

- **Testing**: Test with cached responses without hitting real APIs
- **Debugging**: Inspect cached responses
- **Development Speed**: Faster iteration during development

---

## 🔍 Technical Details

### Request Flow Diagram

```
┌─────────┐         ┌──────────────┐         ┌──────────┐
│ Client  │────────>│ Proxy Server │────────>│  Origin  │
│         │         │              │         │  Server  │
└─────────┘         └──────────────┘         └──────────┘
                           │
                           │ Cache?
                           ▼
                    ┌──────────────┐
                    │   Memory     │
                    │    Cache     │
                    └──────────────┘
```

### Cache Hit Flow

```
Request → Check Cache → Found → Return Cached Response (X-Cache: HIT)
```

### Cache Miss Flow

```
Request → Check Cache → Not Found → Forward to Origin → 
Cache Response → Return Response (X-Cache: MISS)
```

---

## 🎓 Learning Outcomes

After building this project, you'll understand:

1. ✅ **HTTP Protocol**: How HTTP requests/responses work
2. ✅ **Proxy Servers**: How proxies forward and modify requests
3. ✅ **Caching Strategies**: When and how to cache responses
4. ✅ **Concurrent Programming**: Handling multiple requests simultaneously
5. ✅ **CLI Tools**: Building command-line applications
6. ✅ **Network Programming**: Low-level HTTP handling
7. ✅ **Performance Optimization**: Reducing latency and bandwidth

---

## 🔮 Future Enhancements

Potential improvements you could add:

1. **TTL (Time-To-Live)**: Expire cached entries after a certain time
2. **Cache Size Limits**: Limit memory usage with LRU eviction
3. **Distributed Cache**: Use Redis for multi-instance caching
4. **Cache Invalidation**: Smart invalidation strategies
5. **Metrics**: Track cache hit/miss ratios
6. **Configuration File**: YAML/JSON config instead of CLI args
7. **HTTPS Support**: Handle secure connections
8. **Request Filtering**: Cache only specific endpoints

---

## 📝 Example Scenarios

### Scenario 1: API Rate Limiting

**Problem**: API allows 100 requests/minute, but you need 1000 requests

**Solution**: Cache responses to reduce API calls
- First 100 requests → Forward to API
- Next 900 requests → Serve from cache

### Scenario 2: Slow External API

**Problem**: External API takes 2 seconds to respond

**Solution**: Cache responses
- First request → 2 seconds
- Subsequent requests → < 10ms

### Scenario 3: Development Testing

**Problem**: Testing requires consistent API responses

**Solution**: Cache responses during development
- Same request always returns same cached response
- No need to mock APIs

---

## 🛠️ Building & Running

```bash
# Restore dependencies
dotnet restore

# Build
dotnet build

# Run
dotnet run -- --port 3000 --origin http://dummyjson.com

# Publish as standalone executable
dotnet publish -c Release -r osx-x64 --self-contained
```

---

## 📚 Key Concepts Explained

### What is a Proxy Server?

A proxy server acts as an intermediary between clients and servers. It:
- Receives requests from clients
- Forwards them to the destination server
- Returns responses to clients
- Can modify requests/responses in transit

### What is Caching?

Caching stores frequently accessed data in fast storage (memory) to:
- Avoid expensive operations (network calls, database queries)
- Reduce latency
- Improve user experience

### Cache Hit vs Cache Miss

- **Cache Hit**: Requested data found in cache → Fast response
- **Cache Miss**: Data not in cache → Must fetch from origin → Slower response

---

This project demonstrates fundamental concepts used in production systems like:
- CDN (Content Delivery Networks)
- API Gateways
- Reverse Proxies (Nginx, HAProxy)
- Application-level caching (Redis, Memcached)

https://roadmap.sh/projects/caching-server