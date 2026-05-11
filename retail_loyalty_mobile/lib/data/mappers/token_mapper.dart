import 'package:retail_loyalty_mobile/data/dtos/token_response_dto.dart';
import 'package:retail_loyalty_mobile/domain/models/token_session.dart';

extension TokenMapper on TokenResponseDto {
  TokenSession toDomain() => TokenSession(
        accessToken: accessToken,
        expiresAt: expiresAt,
        role: role,
        actorId: actorId,
        displayName: displayName,
      );
}
