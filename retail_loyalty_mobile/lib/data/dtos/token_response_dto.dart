import 'package:retail_loyalty_mobile/data/dtos/json_read.dart';

class TokenResponseDto {
  final String accessToken;
  final DateTime expiresAt;
  final String role;
  final String? actorId;
  final String? displayName;

  const TokenResponseDto({
    required this.accessToken,
    required this.expiresAt,
    required this.role,
    required this.actorId,
    required this.displayName,
  });

  factory TokenResponseDto.fromJson(Map<String, dynamic> json) => TokenResponseDto(
        accessToken: JsonRead.string(json, 'accessToken'),
        expiresAt: JsonRead.dateTime(json, 'expiresAt'),
        role: JsonRead.string(json, 'role'),
        actorId: JsonRead.nullableString(json, 'actorId'),
        displayName: JsonRead.nullableString(json, 'displayName'),
      );
}
