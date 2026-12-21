package io.github.qreitos.projectzone.backend;

import io.smallrye.config.PropertiesConfigSource;
import io.smallrye.config.SmallRyeConfigBuilder;
import io.smallrye.config.SmallRyeConfigBuilderCustomizer;

import java.util.Set;

public final class PackagingGuard implements SmallRyeConfigBuilderCustomizer {
    @Override
    public void configBuilder(SmallRyeConfigBuilder builder) {
        if (System.getProperty("zone.packaging") == null) {
            return;
        }

        // Quarkus passes the resolved sources back to SmallRye when recording runtime defaults.
        // Check each source, including shadowed and profile-specific values, without reading secrets.
        var allowed = Set.of(
                PropertiesConfigSource.NAME.formatted("Build system"),
                PropertiesConfigSource.NAME.formatted("Runtime Properties"),
                PropertiesConfigSource.NAME.formatted(PackagingGuard.class.getResource("/application.properties")));
        for (var source : builder.getSources()) {
            if (source instanceof PropertiesConfigSource && !allowed.contains(source.getName())) {
                throw new IllegalStateException("External properties rejected during packaging");
            }
        }
    }
}
