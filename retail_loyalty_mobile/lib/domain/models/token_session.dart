import 'package:equatable/equatable.dart';

class TokenSession extends Equatable {
  final String accessToken;
  final DateTime expiresAt;
  final String role;
  final String? actorId;
  final String? displayName;

  const TokenSession({
    required this.accessToken,
    required this.expiresAt,
    required this.role,
    required this.actorId,
    required this.displayName,
  });

  bool get isExpired => DateTime.now().toUtc().isAfter(expiresAt.toUtc());

  Map<String, String> toStorageJson() => {
        'accessToken': accessToken,
        'expiresAt': expiresAt.toIso8601String(),
        'role': role,
        if (actorId != null) 'actorId': actorId!,
        if (displayName != null) 'displayName': displayName!,
      };

  factory TokenSession.fromStorageJson(Map<String, String> json) => TokenSession(
        accessToken: json['accessToken'] ?? '',
        expiresAt: DateTime.tryParse(json['expiresAt'] ?? '') ?? DateTime.fromMillisecondsSinceEpoch(0),
        role: json['role'] ?? '',
        actorId: json['actorId'],
        displayName: json['displayName'],
      );

  @override
  List<Object?> get props => [accessToken, expiresAt, role, actorId, displayName];
}
